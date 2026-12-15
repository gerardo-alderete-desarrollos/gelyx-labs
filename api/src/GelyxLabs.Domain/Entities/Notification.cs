namespace GelyxLabs.Domain.Entities;

/// <summary>
/// An internal staff notification. The audience is expressed as a permission
/// key, so the recipient set follows the role/permission matrix instead of a
/// hardcoded role list. Read state is tracked per user.
/// </summary>
public class Notification
{
    public Guid Id { get; set; } = Guid.NewGuid();

    public string Type { get; set; } = string.Empty;

    /// <summary>JSON payload used by the web to render the localized message.</summary>
    public string? DataJson { get; set; }

    public string? Link { get; set; }

    /// <summary>Permission required to see this notification. Null means everyone.</summary>
    public string? Permission { get; set; }

    public DateTimeOffset CreatedAt { get; set; } = DateTimeOffset.UtcNow;
}

public class NotificationRead
{
    public Guid NotificationId { get; set; }

    public Guid UserId { get; set; }

    public DateTimeOffset ReadAt { get; set; } = DateTimeOffset.UtcNow;
}
