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

public sealed record CalendarEventChange(
    string EventId,
    string Status,
    DateTimeOffset? StartsAt,
    DateTimeOffset? EndsAt,
    string? Summary);

public sealed record CalendarEventChanges(
    IReadOnlyList<CalendarEventChange> Events,
    string? NextSyncToken,
    bool SyncTokenInvalid = false);

public interface IGoogleCalendar
{
    /// <summary>
    /// Creates the event in the given calendar. Returns null when the integration
    /// is not configured (calendar sync is optional and must never block booking).
    /// </summary>
    Task<CalendarEventResult?> CreateEventAsync(CalendarEvent calendarEvent, CancellationToken cancellationToken = default);

    Task CancelEventAsync(string calendarId, string eventId, CancellationToken cancellationToken = default);

    /// <summary>
    /// Lists events changed since the last sync token (or the current window on
    /// the first call). Returns null when the integration is not configured and
    /// marks the token as invalid when Google replies 410 Gone.
    /// </summary>
    Task<CalendarEventChanges?> GetEventChangesAsync(string calendarId, string? syncToken, CancellationToken cancellationToken = default);
}
