namespace GelyxLabs.Domain.Entities;

public class Advisor
{
    public Guid Id { get; set; } = Guid.NewGuid();

    public string Name { get; set; } = string.Empty;

    public string Email { get; set; } = string.Empty;

    /// <summary>Google Calendar id for this advisor (used from phase 3 on).</summary>
    public string? CalendarId { get; set; }

    /// <summary>Optional staff user account linked to this advisor.</summary>
    public Guid? UserId { get; set; }

    public bool IsActive { get; set; } = true;

    public int SortOrder { get; set; }
}
