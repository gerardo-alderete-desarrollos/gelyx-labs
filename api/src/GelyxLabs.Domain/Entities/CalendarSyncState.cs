namespace GelyxLabs.Domain.Entities;

/// <summary>
/// Incremental sync cursor for a Google Calendar. Google returns a
/// nextSyncToken on the last page of an events.list call; sending it back only
/// returns events changed since then (including deleted ones).
/// </summary>
public class CalendarSyncState
{
    /// <summary>Google calendar id ("primary" or the advisor's calendar id).</summary>
    public string CalendarId { get; set; } = "primary";

    public string? SyncToken { get; set; }

    public DateTimeOffset UpdatedAt { get; set; } = DateTimeOffset.UtcNow;
}
