namespace GelyxLabs.Api.Services.ClientProjects;

using GelyxLabs.Application.Abstractions.Email;
using GelyxLabs.Application.Features.ClientProjects;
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
}
