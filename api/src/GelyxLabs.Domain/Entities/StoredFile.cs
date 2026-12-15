namespace GelyxLabs.Domain.Entities;

/// <summary>
/// File uploaded by a client (intake attachments, payment receipts).
/// Stored in the database so no external storage credentials are needed;
/// the IFileStorage abstraction allows moving to R2/S3 later.
/// </summary>
public class StoredFile
{
    public Guid Id { get; set; } = Guid.NewGuid();

    public string FileName { get; set; } = string.Empty;

    public string ContentType { get; set; } = string.Empty;

    public long SizeBytes { get; set; }

    public byte[] Content { get; set; } = [];

    /// <summary>intake | receipt</summary>
    public string Scope { get; set; } = string.Empty;

    /// <summary>Token that grants download access (intake or quote token).</summary>
    public string? AccessToken { get; set; }

    public DateTimeOffset CreatedAt { get; set; } = DateTimeOffset.UtcNow;
}
