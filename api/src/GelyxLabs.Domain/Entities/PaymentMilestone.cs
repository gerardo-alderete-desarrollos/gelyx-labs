namespace GelyxLabs.Domain.Entities;

public class PaymentMilestone
{
    public Guid Id { get; set; } = Guid.NewGuid();

    public Guid ClientProjectId { get; set; }

    public Guid? FinalQuoteId { get; set; }

    public string Concept { get; set; } = string.Empty;

    /// <summary>Percentage of the quote total (0-100). Used when Amount is derived from quote.</summary>
    public decimal Percentage { get; set; }

    public decimal Amount { get; set; }

    /// <summary>status | date | manual</summary>
    public string TriggerType { get; set; } = "manual";

    /// <summary>Project status that makes this milestone due when TriggerType is "status".</summary>
    public string? TriggerStatus { get; set; }

    public DateTimeOffset? DueAt { get; set; }

    /// <summary>pending | due | submitted | paid | waived | overdue</summary>
    public string Status { get; set; } = "pending";

    public DateTimeOffset? PaidAt { get; set; }

    public int SortOrder { get; set; }

    public string? WaivedReason { get; set; }

    public int ReminderCount { get; set; }

    public DateTimeOffset? LastReminderAt { get; set; }
}
