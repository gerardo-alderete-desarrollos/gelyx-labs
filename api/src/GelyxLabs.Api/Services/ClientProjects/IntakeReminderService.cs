namespace GelyxLabs.Api.Services.ClientProjects;

using GelyxLabs.Application.Abstractions.Email;
using GelyxLabs.Application.Features.ClientProjects;
using Microsoft.Extensions.DependencyInjection;

/// <summary>
/// Sends reminder emails when a client has not completed their project intake.
/// Runs every hour; the rules live in <see cref="IntakeReminders"/>.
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
            var html = $"""
                <h2>Recordatorio: faltan insumos de tu proyecto</h2>
                <p>Hola {System.Net.WebUtility.HtmlEncode(lead.Name)},</p>
                <p>Para comenzar el desarrollo de <strong>{System.Net.WebUtility.HtmlEncode(project?.Name ?? "tu proyecto")}</strong> necesitamos que completes la información pendiente.</p>
                <p>Puedes continuar aquí: <a href="{link}">{link}</a></p>
                <p>GELYX Labs · gelyxlabs@gmail.com</p>
                """;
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
}
