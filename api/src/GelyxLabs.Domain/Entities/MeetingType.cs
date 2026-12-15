namespace GelyxLabs.Domain.Entities;

public class MeetingType
{
    /// <summary>Stable key, e.g. discovery, first_review, delivery, support_report.</summary>
    public string Key { get; set; } = string.Empty;

    public string Name { get; set; } = string.Empty;

    public int DurationMinutes { get; set; } = 60;

    /// <summary>Optional extra block that can be reserved if the next slot is free.</summary>
    public int ExtensionMinutes { get; set; }

    /// <summary>Only bookable when the lead has a Negocio/Premium support plan.</summary>
    public bool RequiresSupportPlan { get; set; }

    public bool IsActive { get; set; } = true;

    public int SortOrder { get; set; }
}
