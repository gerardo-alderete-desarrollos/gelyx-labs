namespace GelyxLabs.Application.Abstractions.Calendar;

public sealed record CalendarEvent(
    string CalendarId,
    string Summary,
    string Description,
    DateTimeOffset StartsAt,
    DateTimeOffset EndsAt,
    string? AttendeeEmail = null,
    string? Location = null);

public sealed record CalendarEventResult(string? EventId, string? MeetingLink);

public interface IGoogleCalendar
{
    /// <summary>
    /// Creates the event in the given calendar. Returns null when the integration
    /// is not configured (calendar sync is optional and must never block booking).
    /// </summary>
    Task<CalendarEventResult?> CreateEventAsync(CalendarEvent calendarEvent, CancellationToken cancellationToken = default);

    Task CancelEventAsync(string calendarId, string eventId, CancellationToken cancellationToken = default);
}
