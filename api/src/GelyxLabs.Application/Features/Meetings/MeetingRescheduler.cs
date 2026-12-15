namespace GelyxLabs.Application.Features.Meetings;

using GelyxLabs.Application.Abstractions.Calendar;
using GelyxLabs.Application.Abstractions.Email;
using GelyxLabs.Domain.Common;
using GelyxLabs.Domain.Entities;
using Microsoft.Extensions.Configuration;

internal sealed record RescheduleOutcome(MeetingType? Type, IReadOnlyList<DaySlotsDto> Days);

/// <summary>
/// Shared reschedule flow (client self-service and admin): validates the new slot,
/// reassigns the advisor, moves the Google Calendar event, recreates reminders,
/// updates the lead timeline and emails the attendee the updated .ics.
/// </summary>
internal static class MeetingRescheduler
{
    public static async Task<Result<RescheduleOutcome>> ApplyAsync(
        IMeetingsRepository repository,
        IGoogleCalendar googleCalendar,
        IEmailQueue emailQueue,
        IConfiguration configuration,
        Meeting meeting,
        DateTimeOffset startsAt,
        CancellationToken cancellationToken)
    {
        var now = DateTimeOffset.UtcNow;
        var advisors = await repository.GetAdvisorsAsync(true, cancellationToken);
        var holidays = await repository.GetHolidaysAsync(null, cancellationToken);
        var meetings = (await repository.GetMeetingsInRangeAsync(now, now.AddDays(31), cancellationToken))
            .Where(m => m.Id != meeting.Id).ToArray();
        var days = MeetingAvailability.Compute(now, 30, meeting.DurationMinutes, advisors.Count,
            holidays.Select(h => h.Date).ToHashSet(), meetings);
        if (!MeetingAvailability.IsOffered(days, startsAt))
            return Result.Failure<RescheduleOutcome>(MeetingsError.SlotUnavailable);

        var endsAt = startsAt.AddMinutes(meeting.DurationMinutes);
        var advisor = advisors
            .OrderBy(a => meetings.Count(m => m.Status == "confirmed" && m.StartsAt < endsAt && m.StartsAt.AddMinutes(m.DurationMinutes) > startsAt))
            .ThenBy(a => a.SortOrder)
            .FirstOrDefault();

        // Move the calendar event: delete the old one (a new one is created below).
        if (!string.IsNullOrWhiteSpace(meeting.GoogleEventId))
        {
            try
            {
                var previousAdvisor = meeting.AdvisorId is null ? null : await repository.FindAdvisorAsync(meeting.AdvisorId.Value, cancellationToken);
                await googleCalendar.CancelEventAsync(previousAdvisor?.CalendarId ?? "primary", meeting.GoogleEventId, cancellationToken);
            }
            catch
            {
                // Best-effort calendar sync.
            }
        }

        var previousStart = meeting.StartsAt;
        meeting.StartsAt = startsAt;
        meeting.AdvisorId = advisor?.Id;
        var reminders = await repository.GetRemindersAsync(meeting.Id, cancellationToken);
        foreach (var reminder in reminders.Where(r => r.Status == "pending")) reminder.Status = "cancelled";
        await repository.AddRemindersAsync(MeetingReminders.Create(meeting.Id, meeting.StartsAt, now), cancellationToken);
        if (meeting.LeadId is not null)
        {
            var lead = await repository.FindLeadAsync(meeting.LeadId.Value, cancellationToken);
            if (lead is not null)
            {
                lead.MeetingAt = meeting.StartsAt;
                lead.MeetingStatus = "rescheduled";
                await repository.AddLeadActivityAsync(new LeadActivity
                {
                    LeadId = lead.Id,
                    Type = "meeting_rescheduled",
                    Description = $"Reunión reprogramada de {MeetingTexts.Local(previousStart)} a {MeetingTexts.Local(meeting.StartsAt)}"
                }, cancellationToken);
            }
        }
        await repository.SaveChangesAsync(cancellationToken);

        var type = await repository.FindMeetingTypeAsync(meeting.MeetingTypeKey, cancellationToken);
        var typeName = type?.Name ?? meeting.MeetingTypeKey;
        try
        {
            var calendarResult = await googleCalendar.CreateEventAsync(new CalendarEvent(
                advisor?.CalendarId ?? "primary", $"Reunión GELYX Labs: {typeName}",
                $"Reunión reprogramada de {typeName} con GELYX Labs.", meeting.StartsAt, endsAt, meeting.AttendeeEmail), cancellationToken);
            if (calendarResult?.EventId is not null)
            {
                meeting.GoogleEventId = calendarResult.EventId;
                await repository.SaveChangesAsync(cancellationToken);
            }
        }
        catch
        {
            // Best-effort calendar sync.
        }

        var local = TimeZoneInfo.ConvertTime(meeting.StartsAt, MeetingAvailability.TimeZone);
        var localEnd = local.AddMinutes(meeting.DurationMinutes);
        var when = $"{local:dddd d 'de' MMMM 'de' yyyy HH:mm} a {localEnd:HH:mm} (hora de Ciudad de México)";
        var ics = IcsBuilder.Build(meeting.Id, $"Reunión GELYX Labs: {typeName}", "Reunión reprogramada", meeting.StartsAt, localEnd,
            configuration["Leads:NotifyEmail"] ?? "gelyxlabs@gmail.com", meeting.AttendeeEmail);
        var manageUrl = MeetingReminders.ManageUrl(configuration["Web:PublicBaseUrl"] ?? "https://gelyxs-labs.vercel.app", meeting.AttendeeToken ?? "");
        var attendeeHtml = EmailLayout.Wrap(
            "Tu reunión fue reprogramada",
            $"""
            <p><strong>{System.Net.WebUtility.HtmlEncode(typeName)}</strong></p>
            <p>{when}</p>
            <p>Adjuntamos el evento actualizado (.ics). Puedes volver a reprogramar o cancelar (hasta 1 hora antes) desde el botón.</p>
            """,
            "Ver mi reunión", manageUrl);
        await emailQueue.EnqueueAsync(new EmailMessage(meeting.AttendeeEmail, $"Reunión reprogramada: {typeName}", attendeeHtml,
            "es", [new EmailAttachment("reunion-gelyx-labs.ics", "text/calendar; method=REQUEST", System.Text.Encoding.UTF8.GetBytes(ics))]),
            cancellationToken);

        var notifyTo = configuration["Leads:NotifyEmail"];
        if (!string.IsNullOrWhiteSpace(notifyTo))
        {
            var internalHtml = EmailLayout.Wrap(
                "Reunión reprogramada",
                $"""
                <p>Cliente: {System.Net.WebUtility.HtmlEncode(meeting.AttendeeName)} · {System.Net.WebUtility.HtmlEncode(meeting.AttendeeEmail)}</p>
                <p>Nueva fecha: {when}</p>
                """,
                "Ver reunión", manageUrl);
            await emailQueue.EnqueueAsync(new EmailMessage(notifyTo, $"Reunión reprogramada: {meeting.AttendeeName}", internalHtml, "es"), cancellationToken);
        }

        return Result.Success(new RescheduleOutcome(type, days));
    }
}
