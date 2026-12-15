namespace GelyxLabs.Domain.Entities;

/// <summary>
/// Net Promoter Score survey sent to a client after a project is delivered.
/// The token is the only credential for the public answer page.
/// </summary>
public class NpsSurvey
{
    public Guid Id { get; set; } = Guid.NewGuid();

    public Guid ClientProjectId { get; set; }

    public string Token { get; set; } = string.Empty;

    public string Email { get; set; } = string.Empty;

    public string? Name { get; set; }

    /// <summary>pending | answered</summary>
    public string Status { get; set; } = "pending";

    /// <summary>0 to 10.</summary>
    public int? Score { get; set; }

    public string? Comment { get; set; }

    public DateTimeOffset CreatedAt { get; set; } = DateTimeOffset.UtcNow;

    public DateTimeOffset? SentAt { get; set; }

    public DateTimeOffset? AnsweredAt { get; set; }
}
