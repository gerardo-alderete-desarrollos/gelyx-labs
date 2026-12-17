namespace GelyxLabs.Domain.Entities;

/// <summary>Fiscal data of a client (receiver), reused across its invoices.</summary>
public class BillingProfile
{
    public Guid Id { get; set; } = Guid.NewGuid();

    public Guid LeadId { get; set; }

    public string Rfc { get; set; } = string.Empty;

    public string LegalName { get; set; } = string.Empty;

    /// <summary>SAT regime key of the receiver (e.g. 601, 612, 616).</summary>
    public string TaxRegime { get; set; } = string.Empty;

    /// <summary>Postal code of the receiver's fiscal address.</summary>
    public string PostalCode { get; set; } = string.Empty;

    /// <summary>Default CFDI use (e.g. G03, S01).</summary>
    public string CfdiUse { get; set; } = "G03";

    public string Email { get; set; } = string.Empty;

    public DateTimeOffset CreatedAt { get; set; } = DateTimeOffset.UtcNow;

    public DateTimeOffset UpdatedAt { get; set; } = DateTimeOffset.UtcNow;
}

/// <summary>CFDI invoice issued for a verified payment receipt.</summary>
public class Invoice
{
    public Guid Id { get; set; } = Guid.NewGuid();

    public Guid ClientProjectId { get; set; }

    public Guid? PaymentReceiptId { get; set; }

    public Guid? LeadId { get; set; }

    /// <summary>draft | stamped | cancelled | error</summary>
    public string Status { get; set; } = "draft";

    /// <summary>ingreso | egreso</summary>
    public string Type { get; set; } = "ingreso";

    public string Series { get; set; } = "A";

    public int Folio { get; set; }

    /// <summary>SAT UUID (Timbre Fiscal Digital).</summary>
    public string? Uuid { get; set; }

    public string ReceiverRfc { get; set; } = string.Empty;

    public string ReceiverName { get; set; } = string.Empty;

    public string ReceiverTaxRegime { get; set; } = string.Empty;

    public string ReceiverPostalCode { get; set; } = string.Empty;

    public string CfdiUse { get; set; } = "G03";

    /// <summary>SAT payment form: 03 transfer, 04 credit card, 28 debit card, 99 to define.</summary>
    public string PaymentForm { get; set; } = "03";

    /// <summary>PUE (paid at issuance) or PPD (deferred).</summary>
    public string PaymentMethod { get; set; } = "PUE";

    public string Currency { get; set; } = "MXN";

    public decimal Subtotal { get; set; }

    /// <summary>Transferred IVA.</summary>
    public decimal Tax { get; set; }

    public decimal RetentionIsr { get; set; }

    public decimal RetentionIva { get; set; }

    /// <summary>Subtotal + Tax - retentions.</summary>
    public decimal Total { get; set; }

    /// <summary>Concepts: [{ concept, quantity, unitPrice }].</summary>
    public string ItemsJson { get; set; } = "[]";

    public string? Conditions { get; set; }

    public string? XmlContent { get; set; }

    public string? PacName { get; set; }

    public string? PacResponseJson { get; set; }

    public string? ErrorCode { get; set; }

    public string? CancelReason { get; set; }

    public Guid? CreatedByUserId { get; set; }

    public DateTimeOffset CreatedAt { get; set; } = DateTimeOffset.UtcNow;

    public DateTimeOffset? StampedAt { get; set; }

    public DateTimeOffset? CancelledAt { get; set; }
}
