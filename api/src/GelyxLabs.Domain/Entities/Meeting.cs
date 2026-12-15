namespace GelyxLabs.Domain.Entities;

public class Meeting
{
    public Guid Id { get; set; } = Guid.NewGuid();

    public Guid? LeadId { get; set; }

    public string MeetingTypeKey { get; set; } = "discovery";

    public Guid? AdvisorId { get; set; }

    /// <summary>Start of the meeting in UTC.</summary>
    public DateTimeOffset StartsAt { get; set; }

    public int DurationMinutes { get; set; } = 60;

    /// <summary>confirmed | cancelled</summary>
    public string Status { get; set; } = "confirmed";

    public string AttendeeName { get; set; } = string.Empty;

    public string AttendeeEmail { get; set; } = string.Empty;

    public string? AttendeePhone { get; set; }

    public string? GoogleEventId { get; set; }

    public DateTimeOffset CreatedAt { get; set; } = DateTimeOffset.UtcNow;
}
