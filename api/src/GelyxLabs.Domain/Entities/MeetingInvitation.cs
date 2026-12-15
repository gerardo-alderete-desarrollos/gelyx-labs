namespace GelyxLabs.Domain.Entities;

public class MeetingInvitation
{
    public Guid Id { get; set; } = Guid.NewGuid();

    public Guid LeadId { get; set; }

    public string MeetingTypeKey { get; set; } = "discovery";

    /// <summary>Opaque public token used in the booking link.</summary>
    public string Token { get; set; } = string.Empty;

    public DateTimeOffset? ExpiresAt { get; set; }

    public bool IsUsed { get; set; }

    public DateTimeOffset CreatedAt { get; set; } = DateTimeOffset.UtcNow;
}
