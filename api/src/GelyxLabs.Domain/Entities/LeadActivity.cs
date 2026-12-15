namespace GelyxLabs.Domain.Entities;

/// <summary>Timeline entry for a lead: first contact, follow-ups, meetings, notes.</summary>
public class LeadActivity
{
    public Guid Id { get; set; } = Guid.NewGuid();

    public Guid LeadId { get; set; }

    /// <summary>created | status_changed | note | responded | meeting_scheduled | meeting_rescheduled | meeting_cancelled</summary>
    public string Type { get; set; } = string.Empty;

    public string Description { get; set; } = string.Empty;

    public DateTimeOffset CreatedAt { get; set; } = DateTimeOffset.UtcNow;
}
