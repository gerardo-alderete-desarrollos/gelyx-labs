namespace GelyxLabs.Domain.Entities;

public class FinalQuote
{
    public Guid Id { get; set; } = Guid.NewGuid();

    public Guid ClientProjectId { get; set; }

    public int Version { get; set; } = 1;

    /// <summary>Business folio, e.g. GLX-C-2026-0001.</summary>
    public string? Folio { get; set; }

    /// <summary>JSON array of items: [{ concept, quantity, unitPrice }].</summary>
    public string ItemsJson { get; set; } = "[]";

    public decimal Subtotal { get; set; }

    public decimal Tax { get; set; }

    public decimal Total { get; set; }

    /// <summary>Deposit (anticipo) agreed for this quote.</summary>
    public decimal DepositAmount { get; set; }

    public string? Conditions { get; set; }

    /// <summary>Estimated delivery date agreed with the client; shown in the contract.</summary>
    public DateTimeOffset? EstimatedDeliveryAt { get; set; }

    /// <summary>draft | sent | signed_by_client | signed_both | superseded</summary>
    public string Status { get; set; } = "draft";

    public string Token { get; set; } = string.Empty;

    /// <summary>SHA-256 of the canonical quote content, fixed when sent for signature.</summary>
    public string? DocumentHash { get; set; }

    public DateTimeOffset CreatedAt { get; set; } = DateTimeOffset.UtcNow;

    public DateTimeOffset? SentAt { get; set; }

    public DateTimeOffset? LockedAt { get; set; }

    public int ReceiptReminderCount { get; set; }

    public DateTimeOffset? LastReceiptReminderAt { get; set; }

    public string? RejectionReason { get; set; }

    public DateTimeOffset? RejectedAt { get; set; }

    public DateTimeOffset? TokenExpiresAt { get; set; }

    public string? OtpHash { get; set; }

    public DateTimeOffset? OtpExpiresAt { get; set; }

    public int OtpAttempts { get; set; }
}

public class QuoteSignature
{
    public Guid Id { get; set; } = Guid.NewGuid();

    public Guid FinalQuoteId { get; set; }

    /// <summary>client | gelyx</summary>
    public string SignerType { get; set; } = "client";

    public string SignerName { get; set; } = string.Empty;

    public string? SignerEmail { get; set; }

    public string? SignerRfc { get; set; }

    public string? SignerPosition { get; set; }

    public DateTimeOffset SignedAt { get; set; } = DateTimeOffset.UtcNow;

    public string? Ip { get; set; }

    public string? UserAgent { get; set; }

    public string DocumentHash { get; set; } = string.Empty;

    /// <summary>Immutable HTML snapshot of the quote + signature at signing time.</summary>
    public string? DocumentSnapshot { get; set; }
}

public class PaymentReceipt
{
    public Guid Id { get; set; } = Guid.NewGuid();

    public Guid ClientProjectId { get; set; }

    public Guid? FinalQuoteId { get; set; }

    public Guid? MilestoneId { get; set; }

    public decimal Amount { get; set; }

    public string? Reference { get; set; }

    /// <summary>Link to the receipt file (Drive, etc.) or note that it was sent by email.</summary>
    public string? Link { get; set; }

    /// <summary>pending | verified | rejected</summary>
    public string Status { get; set; } = "pending";

    public DateTimeOffset ReceivedAt { get; set; } = DateTimeOffset.UtcNow;

    public DateTimeOffset? VerifiedAt { get; set; }
}
