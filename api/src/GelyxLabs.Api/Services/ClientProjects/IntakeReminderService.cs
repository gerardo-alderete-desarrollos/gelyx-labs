namespace GelyxLabs.Api.Services.ClientProjects;

using GelyxLabs.Application.Abstractions.Email;
using GelyxLabs.Application.Features.ClientProjects;
using GelyxLabs.Application.Features.Notifications;
using Microsoft.Extensions.DependencyInjection;

/// <summary>
/// Hourly client follow-up: reminds incomplete intakes and signed quotes whose
/// deposit receipt is still missing. Rules live in <see cref="IntakeReminders"/>
/// and <see cref="ReceiptReminders"/>.
/// </summary>
public sealed class IntakeReminderService : BackgroundService
{
    private static readonly TimeSpan Interval = TimeSpan.FromHours(1);
    private readonly IServiceScopeFactory _scopeFactory;
    private readonly ILogger<IntakeReminderService> _logger;

    public IntakeReminderService(IServiceScopeFactory scopeFactory, ILogger<IntakeReminderService> logger)
    {
        _scopeFactory = scopeFactory;
        _logger = logger;
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        while (!stoppingToken.IsCancellationRequested)
        {
            try
            {
                await ProcessAsync(stoppingToken);
            }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
            {
                break;
            }
            catch (Exception ex)
            {
                _logger.LogWarning(ex, "Intake reminder processing failed.");
            }

            try
            {
                await Task.Delay(Interval, stoppingToken);
            }
            catch (TaskCanceledException)
            {
                break;
            }
        }
    }

    internal async Task ProcessAsync(CancellationToken cancellationToken)
    {
        using var scope = _scopeFactory.CreateScope();
        await ProcessReceiptRemindersAsync(scope.ServiceProvider, cancellationToken);
        await ProcessMilestoneRemindersAsync(scope.ServiceProvider, cancellationToken);
        await ProcessSupportLifecycleAsync(scope.ServiceProvider, cancellationToken);
        var repository = scope.ServiceProvider.GetRequiredService<IClientProjectsRepository>();
        var emailQueue = scope.ServiceProvider.GetRequiredService<IEmailQueue>();
        var configuration = scope.ServiceProvider.GetRequiredService<IConfiguration>();

        var now = DateTimeOffset.UtcNow;
        var intakes = await repository.GetPendingIntakesAsync(cancellationToken);
        var sent = 0;
        foreach (var intake in intakes.Where(i => IntakeReminders.ShouldRemind(i, now)))
        {
            var project = await repository.FindProjectAsync(intake.ClientProjectId, cancellationToken);
            var lead = project?.LeadId is null ? null : await repository.FindLeadAsync(project.LeadId.Value, cancellationToken);
            if (lead is null || string.IsNullOrWhiteSpace(lead.Email)) continue;

            var baseUrl = (configuration["Web:PublicBaseUrl"] ?? "https://gelyxs-labs.vercel.app").TrimEnd('/');
            var link = $"{baseUrl}/insumos/{intake.Token}";
            var html = EmailLayout.Wrap(
                "Recordatorio: faltan insumos de tu proyecto",
                $"""
                <p>Hola {System.Net.WebUtility.HtmlEncode(lead.Name)},</p>
                <p>Para comenzar el desarrollo de <strong>{System.Net.WebUtility.HtmlEncode(project?.Name ?? "tu proyecto")}</strong> necesitamos que completes la información pendiente.</p>
                """,
                "Completar insumos", link);
            await emailQueue.EnqueueAsync(new EmailMessage(lead.Email, $"Recordatorio: insumos pendientes de {project?.Name ?? "tu proyecto"}", html, "es"), cancellationToken);
            intake.ReminderCount++;
            intake.LastReminderAt = now;
            sent++;
        }
        if (sent > 0)
        {
            await repository.SaveChangesAsync(cancellationToken);
            _logger.LogInformation("Sent {Count} intake reminders.", sent);
        }
    }

    private async Task ProcessReceiptRemindersAsync(IServiceProvider services, CancellationToken cancellationToken)
    {
        var quotes = services.GetRequiredService<IFinalQuotesRepository>();
        var emailQueue = services.GetRequiredService<IEmailQueue>();
        var configuration = services.GetRequiredService<IConfiguration>();
        var now = DateTimeOffset.UtcNow;
        var sent = 0;

        foreach (var quote in await quotes.GetSignedQuotesWithPendingReceiptAsync(cancellationToken))
        {
            var receipts = await quotes.GetReceiptsAsync(quote.ClientProjectId, cancellationToken);
            var hasVerified = receipts.Any(r => r.Status == "verified");
            if (!ReceiptReminders.ShouldRemind(quote, hasVerified, now)) continue;

            var project = await quotes.FindProjectAsync(quote.ClientProjectId, cancellationToken);
            var lead = project?.LeadId is null ? null : await quotes.FindLeadAsync(project.LeadId.Value, cancellationToken);
            if (lead is null || string.IsNullOrWhiteSpace(lead.Email)) continue;

            var link = $"{(configuration["Web:PublicBaseUrl"] ?? "https://gelyxs-labs.vercel.app").TrimEnd('/')}/firma/{quote.Token}";
            var html = EmailLayout.Wrap(
                "Falta registrar tu comprobante de pago",
                $"""
                <p>Hola {System.Net.WebUtility.HtmlEncode(lead.Name)},</p>
                <p>Firmaste la cotización de <strong>{System.Net.WebUtility.HtmlEncode(project?.Name ?? "tu proyecto")}</strong>, pero aún no hemos recibido tu comprobante del anticipo.</p>
                <p>Si ya hiciste la transferencia, registra tu comprobante para que podamos comenzar.</p>
                """,
                "Registrar comprobante", link);
            await emailQueue.EnqueueAsync(new EmailMessage(lead.Email, $"Recordatorio: comprobante pendiente de {project?.Name ?? "tu proyecto"}", html, "es"), cancellationToken);
            quote.ReceiptReminderCount++;
            quote.LastReceiptReminderAt = now;
            sent++;
        }

        if (sent > 0)
        {
            await quotes.SaveChangesAsync(cancellationToken);
            _logger.LogInformation("Sent {Count} receipt reminders.", sent);
        }
    }

    private async Task ProcessMilestoneRemindersAsync(IServiceProvider services, CancellationToken cancellationToken)
    {
        var quotes = services.GetRequiredService<IFinalQuotesRepository>();
        var notifications = services.GetRequiredService<INotificationService>();
        var emailQueue = services.GetRequiredService<IEmailQueue>();
        var configuration = services.GetRequiredService<IConfiguration>();
        var now = DateTimeOffset.UtcNow;
        var sent = 0;

        var milestones = await quotes.GetMilestonesDueAsync(now, cancellationToken);
        foreach (var milestone in milestones)
        {
            var becameOverdue = MilestoneReminders.IsOverdue(milestone, now);
            if (becameOverdue) milestone.Status = "overdue";
            var shouldRemind = MilestoneReminders.ShouldRemind(milestone, now);
            if (!becameOverdue && !shouldRemind) continue;

            var project = await quotes.FindProjectAsync(milestone.ClientProjectId, cancellationToken);
            if (becameOverdue)
            {
                await notifications.NotifyAsync(new NotificationRequest(
                    "milestone.overdue",
                    new Dictionary<string, object?>
                    {
                        ["project"] = project?.Name ?? "Proyecto",
                        ["concept"] = milestone.Concept,
                        ["amount"] = milestone.Amount.ToString("N2")
                    },
                    "/dashboard/client-projects",
                    "client-projects.read"), cancellationToken);
            }

            if (!shouldRemind) continue;
            var lead = project?.LeadId is null ? null : await quotes.FindLeadAsync(project.LeadId.Value, cancellationToken);
            if (lead is null || string.IsNullOrWhiteSpace(lead.Email)) continue;

            var baseUrl = (configuration["Web:PublicBaseUrl"] ?? "https://gelyxs-labs.vercel.app").TrimEnd('/');
            var quote = milestone.FinalQuoteId is null
                ? null
                : (await quotes.GetFinalQuotesAsync(milestone.ClientProjectId, cancellationToken)).FirstOrDefault(q => q.Id == milestone.FinalQuoteId);
            var link = quote is null ? baseUrl : $"{baseUrl}/firma/{quote.Token}";
            var html = EmailLayout.Wrap(
                "Hito de pago pendiente",
                $"""
                <p>Hola {System.Net.WebUtility.HtmlEncode(lead.Name)},</p>
                <p>El hito <strong>{System.Net.WebUtility.HtmlEncode(milestone.Concept)}</strong> por <strong>${milestone.Amount:N2}</strong> de <strong>{System.Net.WebUtility.HtmlEncode(project?.Name ?? "tu proyecto")}</strong> está pendiente de pago.</p>
                <p>Puedes consultar el plan de pagos y registrar tu comprobante en el siguiente enlace.</p>
                """,
                "Ver plan de pagos", link);
            await emailQueue.EnqueueAsync(new EmailMessage(lead.Email, $"Pago pendiente: {milestone.Concept} - {project?.Name ?? "tu proyecto"}", html, "es"), cancellationToken);
            milestone.ReminderCount++;
            milestone.LastReminderAt = now;
            sent++;
        }

        if (milestones.Count > 0)
        {
            await quotes.SaveChangesAsync(cancellationToken);
            if (sent > 0) _logger.LogInformation("Sent {Count} milestone reminders.", sent);
        }
    }

    private async Task ProcessSupportLifecycleAsync(IServiceProvider services, CancellationToken cancellationToken)
    {
        var repository = services.GetRequiredService<IClientProjectsRepository>();
        var auditLogger = services.GetRequiredService<GelyxLabs.Application.Abstractions.Audit.IAuditLogger>();
        var now = DateTimeOffset.UtcNow;
        var projects = await repository.GetProjectsForLifecycleAsync(now.AddDays(-ProjectWorkflow.WarrantyDays), cancellationToken);
        var changed = 0;
        foreach (var project in projects)
        {
            var from = project.Status;
            if (from == "done")
            {
                project.Status = "support";
            }
            else if (ProjectWorkflow.WarrantyExpired(project.CompletedAt, now) && string.IsNullOrWhiteSpace(project.SupportPlanName))
            {
                project.Status = "no_support";
            }
            if (project.Status == from) continue;
            changed++;
            await auditLogger.LogAsync("client_project.status_automated", "client_project", project.Id.ToString(),
                new Dictionary<string, object?> { ["from"] = from, ["to"] = project.Status, ["reason"] = "support_lifecycle" }, cancellationToken);
        }
        if (changed > 0)
        {
            await repository.SaveChangesAsync(cancellationToken);
            _logger.LogInformation("Applied {Count} support lifecycle changes.", changed);
        }
    }
}
