namespace GelyxLabs.Api.Services.Meetings;

using System.Globalization;
using GelyxLabs.Application.Abstractions.Email;
using GelyxLabs.Application.Features.Meetings;
using Microsoft.Extensions.DependencyInjection;

/// <summary>
/// Sends the pending meeting reminders (24 h, 1 h, 30 min, 15 min before) by
/// polling the meeting_reminders table every minute.
/// </summary>
public sealed class MeetingReminderService : BackgroundService
{
    private static readonly TimeSpan Interval = TimeSpan.FromMinutes(1);
    private readonly IServiceScopeFactory _scopeFactory;
    private readonly ILogger<MeetingReminderService> _logger;

    public MeetingReminderService(IServiceScopeFactory scopeFactory, ILogger<MeetingReminderService> logger)
    {
        _scopeFactory = scopeFactory;
        _logger = logger;
    }

    private DateTimeOffset? _lastMaintenance;

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        while (!stoppingToken.IsCancellationRequested)
        {
            try
            {
                await ProcessDueRemindersAsync(stoppingToken);
                await RunMaintenanceAsync(stoppingToken);
            }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
            {
                break;
            }
            catch (Exception ex)
            {
                _logger.LogWarning(ex, "Meeting reminder processing failed.");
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

    internal async Task ProcessDueRemindersAsync(CancellationToken cancellationToken)
    {
        using var scope = _scopeFactory.CreateScope();
        var repository = scope.ServiceProvider.GetRequiredService<IMeetingsRepository>();
        var emailQueue = scope.ServiceProvider.GetRequiredService<IEmailQueue>();
        var configuration = scope.ServiceProvider.GetRequiredService<IConfiguration>();

        await MarkPastMeetingsDoneAsync(repository, cancellationToken);

        var due = await repository.GetDueRemindersAsync(DateTimeOffset.UtcNow, cancellationToken);
        if (due.Count == 0) return;

        var processed = 0;
        foreach (var reminder in due)
        {
            var meeting = await repository.FindMeetingAsync(reminder.MeetingId, cancellationToken);
            if (meeting is null || meeting.Status != "confirmed")
            {
                reminder.Status = "cancelled";
                await repository.SaveChangesAsync(cancellationToken);
                continue;
            }

            var type = await repository.FindMeetingTypeAsync(meeting.MeetingTypeKey, cancellationToken);
            var local = TimeZoneInfo.ConvertTime(meeting.StartsAt, MeetingAvailability.TimeZone);
            var culture = CultureInfo.GetCultureInfo("es-MX");
            var when = local.ToString("dddd d 'de' MMMM 'de' yyyy, HH:mm", culture);
            var relative = reminder.Kind switch
            {
                "24h" => "mañana",
                "1h" => "en 1 hora",
                "30m" => "en 30 minutos",
                _ => "en 15 minutos"
            };
            var manageUrl = MeetingReminders.ManageUrl(
                configuration["Web:PublicBaseUrl"] ?? "https://gelyxs-labs.vercel.app",
                meeting.AttendeeToken ?? "");
            var html = $"""
                <h2>Recordatorio de tu reunión</h2>
                <p>Tienes una reunión con GELYX Labs <strong>{relative}</strong>.</p>
                <p><strong>{System.Net.WebUtility.HtmlEncode(type?.Name ?? "Reunión")}</strong></p>
                <p>{when} (hora de Ciudad de México)</p>
                <p><a href="{manageUrl}">Ver, cancelar o reprogramar</a> (hasta 1 hora antes).</p>
                <p>GELYX Labs · gelyxlabs@gmail.com</p>
                """;
            await emailQueue.EnqueueAsync(new EmailMessage(meeting.AttendeeEmail, $"Recordatorio: {type?.Name ?? "tu reunión"} {relative}", html, "es"), cancellationToken);
            reminder.SentAt = DateTimeOffset.UtcNow;
            reminder.Status = "sent";
            processed++;
        }

        await repository.SaveChangesAsync(cancellationToken);
        _logger.LogInformation("Processed {Count} meeting reminders.", processed);
    }

    private async Task RunMaintenanceAsync(CancellationToken cancellationToken)
    {
        var now = DateTimeOffset.UtcNow;
        if (!MeetingReminders.IsMaintenanceDue(_lastMaintenance, now, TimeSpan.FromHours(24))) return;
        _lastMaintenance = now;

        using var scope = _scopeFactory.CreateScope();
        var repository = scope.ServiceProvider.GetRequiredService<IMeetingsRepository>();
        var deletedInvitations = await repository.DeleteExpiredInvitationsAsync(now.AddDays(-7), cancellationToken);
        var deletedMeetings = await repository.DeleteClosedMeetingsAsync(now.AddDays(-180), cancellationToken);
        if (deletedInvitations + deletedMeetings > 0)
        {
            _logger.LogInformation("Maintenance: removed {Invitations} expired invitations and {Meetings} old meetings.", deletedInvitations, deletedMeetings);
        }
    }

    private static async Task MarkPastMeetingsDoneAsync(IMeetingsRepository repository, CancellationToken cancellationToken)
    {
        var now = DateTimeOffset.UtcNow;
        var candidates = await repository.GetMeetingsStartingBeforeAsync(now, cancellationToken);
        var changed = 0;
        foreach (var meeting in candidates.Where(m => MeetingReminders.ShouldMarkDone(m, now)))
        {
            meeting.Status = "done";
            if (meeting.LeadId is not null)
            {
                var lead = await repository.FindLeadAsync(meeting.LeadId.Value, cancellationToken);
                if (lead is not null && lead.MeetingAt == meeting.StartsAt)
                {
                    lead.MeetingStatus = "done";
                }
            }
            changed++;
        }
        if (changed > 0) await repository.SaveChangesAsync(cancellationToken);
    }
}
