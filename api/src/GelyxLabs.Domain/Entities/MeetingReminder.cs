namespace GelyxLabs.Domain.Entities;

public class MeetingReminder
{
    public Guid Id { get; set; } = Guid.NewGuid();

    public Guid MeetingId { get; set; }

    /// <summary>24h | 1h | 30m | 15m</summary>
    public string Kind { get; set; } = string.Empty;

    public DateTimeOffset SendAt { get; set; }

    public DateTimeOffset? SentAt { get; set; }

    /// <summary>pending | sent | failed | cancelled</summary>
    public string Status { get; set; } = "pending";
}
