namespace GelyxLabs.Domain.Entities;

public class ClientProject
{
    public Guid Id { get; set; } = Guid.NewGuid();

    public Guid? LeadId { get; set; }

    public string Name { get; set; } = string.Empty;

    /// <summary>Business folio, e.g. GLX-P-2026-0001.</summary>
    public string? Folio { get; set; }

    /// <summary>quoted | accepted | intake | in_development | first_review | delivery | done | support</summary>
    public string Status { get; set; } = "quoted";

    public string? SupportPlanName { get; set; }

    public DateTimeOffset CreatedAt { get; set; } = DateTimeOffset.UtcNow;

    public DateTimeOffset? StartedAt { get; set; }
}

public class ProjectIntake
{
    public Guid Id { get; set; } = Guid.NewGuid();

    public Guid ClientProjectId { get; set; }

    public string Token { get; set; } = string.Empty;

    /// <summary>pending | in_progress | submitted | approved</summary>
    public string Status { get; set; } = "pending";

    public DateTimeOffset CreatedAt { get; set; } = DateTimeOffset.UtcNow;

    public DateTimeOffset? SubmittedAt { get; set; }

    public DateTimeOffset? ApprovedAt { get; set; }

    public int ReminderCount { get; set; }

    public DateTimeOffset? LastReminderAt { get; set; }

    public DateTimeOffset? TokenExpiresAt { get; set; }
}

public class ProjectIntakeItem
{
    public Guid Id { get; set; } = Guid.NewGuid();

    public Guid IntakeId { get; set; }

    /// <summary>identity | texts | images | products | domain | access | references | functionality</summary>
    public string Category { get; set; } = string.Empty;

    public string Key { get; set; } = string.Empty;

    public string Label { get; set; } = string.Empty;

    public string? Value { get; set; }

    /// <summary>pending | received | approved | not_applicable</summary>
    public string Status { get; set; } = "pending";

    public bool IsRequired { get; set; }

    public int SortOrder { get; set; }
}
