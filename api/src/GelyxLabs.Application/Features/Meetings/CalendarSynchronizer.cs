namespace GelyxLabs.Application.Features.Meetings;

using GelyxLabs.Application.Abstractions.Calendar;
using GelyxLabs.Application.Features.Notifications;
using GelyxLabs.Domain.Entities;

public interface ICalendarSynchronizer
{
    /// <summary>
    /// Pulls incremental changes from Google Calendar for every calendar in use
    /// and reconciles them into meetings. Returns the number of applied changes.
    /// </summary>
    Task<int> SyncAsync(CancellationToken cancellationToken);
}

public enum CalendarMeetingAction
{
    None,
    Cancel,
    Move
}

public sealed record CalendarMeetingDecision(
    CalendarMeetingAction Action,
    DateTimeOffset? StartsAt = null,
    int? DurationMinutes = null)
{
    public static readonly CalendarMeetingDecision None = new(CalendarMeetingAction.None);
}

/// <summary>
/// Pure rules that decide what an external calendar change means for a meeting.
/// Google is the source of truth for schedule changes made outside the app;
/// cancelled events cancel the meeting and moved events reschedule it.
/// </summary>
public static class CalendarReconciler
{
    public static CalendarMeetingDecision Decide(Meeting meeting, CalendarEventChange change)
    {
        if (meeting.Status != "confirmed") return CalendarMeetingDecision.None;
        if (change.Status == "cancelled") return new(CalendarMeetingAction.Cancel);
        if (change.StartsAt is not { } startsAt || startsAt == meeting.StartsAt) return CalendarMeetingDecision.None;

        var duration = change.EndsAt is { } endsAt && endsAt > startsAt
            ? (int?)Math.Max(15, (int)Math.Round((endsAt - startsAt).TotalMinutes))
            : null;
        return new(CalendarMeetingAction.Move, startsAt, duration);
    }
}

public sealed class CalendarSynchronizer(
    IMeetingsRepository repository,
    IGoogleCalendar googleCalendar,
    INotificationService notificationService) : ICalendarSynchronizer
{
    public async Task<int> SyncAsync(CancellationToken cancellationToken)
    {
        var calendarIds = await repository.GetCalendarIdsInUseAsync(cancellationToken);
        var applied = 0;

        foreach (var calendarId in calendarIds)
        {
            var state = await repository.FindCalendarSyncStateAsync(calendarId, cancellationToken);
            var changes = await googleCalendar.GetEventChangesAsync(calendarId, state?.SyncToken, cancellationToken);
            if (changes is null) return applied; // Integration not configured.

            if (changes.SyncTokenInvalid)
            {
                // Cursor expired: clear it and do a full window sync on the next run.
                if (state is not null) await repository.SaveCalendarSyncStateAsync(calendarId, null, cancellationToken);
                continue;
            }

            foreach (var change in changes.Events)
            {
                applied += await ApplyAsync(change, cancellationToken);
            }

            if (!string.IsNullOrWhiteSpace(changes.NextSyncToken))
            {
                await repository.SaveCalendarSyncStateAsync(calendarId, changes.NextSyncToken, cancellationToken);
            }
        }

        return applied;
    }

    private async Task<int> ApplyAsync(CalendarEventChange change, CancellationToken cancellationToken)
    {
        var meeting = await repository.FindMeetingByGoogleEventIdAsync(change.EventId, cancellationToken);
        if (meeting is null) return 0;

        var decision = CalendarReconciler.Decide(meeting, change);
        if (decision.Action == CalendarMeetingAction.None) return 0;

        if (decision.Action == CalendarMeetingAction.Cancel)
        {
            meeting.Status = "cancelled";
            var reminders = await repository.GetRemindersAsync(meeting.Id, cancellationToken);
            foreach (var reminder in reminders.Where(reminder => reminder.Status == "pending")) reminder.Status = "cancelled";
            if (meeting.LeadId is { } leadId && await repository.FindLeadAsync(leadId, cancellationToken) is { } lead)
            {
                lead.MeetingStatus = "cancelled";
                await repository.AddLeadActivityAsync(new LeadActivity
                {
                    LeadId = lead.Id,
                    Type = "meeting_cancelled",
                    Description = "Reunión cancelada desde Google Calendar"
                }, cancellationToken);
            }
            await repository.SaveChangesAsync(cancellationToken);
            await notificationService.NotifyAsync(new NotificationRequest(
                "meeting.cancelled",
                new Dictionary<string, object?> { ["name"] = meeting.AttendeeName },
                "/dashboard/meetings",
                "meetings.read"), cancellationToken);
            return 1;
        }

        var previousStart = meeting.StartsAt;
        meeting.StartsAt = decision.StartsAt!.Value;
        if (decision.DurationMinutes is { } duration) meeting.DurationMinutes = duration;

        var pending = await repository.GetRemindersAsync(meeting.Id, cancellationToken);
        foreach (var reminder in pending.Where(reminder => reminder.Status == "pending")) reminder.Status = "cancelled";
        await repository.AddRemindersAsync(MeetingReminders.Create(meeting.Id, meeting.StartsAt, DateTimeOffset.UtcNow), cancellationToken);

        if (meeting.LeadId is { } movedLeadId && await repository.FindLeadAsync(movedLeadId, cancellationToken) is { } movedLead)
        {
            movedLead.MeetingAt = meeting.StartsAt;
            movedLead.MeetingStatus = "rescheduled";
            await repository.AddLeadActivityAsync(new LeadActivity
            {
                LeadId = movedLead.Id,
                Type = "meeting_rescheduled",
                Description = $"Reunión reprogramada desde Google Calendar: {MeetingTexts.Local(previousStart)} → {MeetingTexts.Local(meeting.StartsAt)}"
            }, cancellationToken);
        }
        await repository.SaveChangesAsync(cancellationToken);
        await notificationService.NotifyAsync(new NotificationRequest(
            "meeting.rescheduled",
            new Dictionary<string, object?> { ["name"] = meeting.AttendeeName },
            "/dashboard/meetings",
            "meetings.read"), cancellationToken);
        return 1;
    }
}
