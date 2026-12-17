namespace GelyxLabs.Application.Features.Billing;

using GelyxLabs.Application.Abstractions.Cqrs;
using GelyxLabs.Domain.Entities;
using GelyxLabs.Domain.Errors;

// ── CFDI contracts ──────────────────────────────────────────────────────────

public sealed record CfdiConcept(string Description, decimal Quantity, decimal UnitPrice, string ProductKey = "84111506", string UnitKey = "E48");

/// <summary>Provider-neutral CFDI document. The PAC adapter serializes it into its own API.</summary>
public sealed record CfdiDocument(
    string Series,
    int Folio,
    DateTimeOffset IssuedAt,
    string IssuerRfc,
    string IssuerName,
    string IssuerTaxRegime,
    string IssuerPostalCode,
    string ReceiverRfc,
    string ReceiverName,
    string ReceiverTaxRegime,
    string ReceiverPostalCode,
    string CfdiUse,
    IReadOnlyList<CfdiConcept> Concepts,
    decimal Subtotal,
    decimal Tax,
    decimal RetentionIsr,
    decimal RetentionIva,
    decimal Total,
    string PaymentForm,
    string PaymentMethod,
    string Currency,
    string? Conditions);

public sealed record PacStampResult(string Uuid, string Xml, DateTimeOffset StampedAt, string PacName);

/// <summary>Stamping provider (PAC). Implementations live in Infrastructure.</summary>
public interface IPacService
{
    string Name { get; }

    Task<GelyxLabs.Domain.Common.Result<PacStampResult>> StampAsync(CfdiDocument document, CancellationToken cancellationToken);

    Task<GelyxLabs.Domain.Common.Result> CancelAsync(string uuid, string reason, CancellationToken cancellationToken);
}

// ── API contracts ──────────────────────────────────────────────────────────

public sealed record ReceiverInput(string Rfc, string LegalName, string TaxRegime, string PostalCode, string CfdiUse, string Email);

public sealed record CreateInvoiceCommand(
    Guid ReceiptId,
    ReceiverInput Receiver,
    string? PaymentForm = null,
    decimal? RetentionIsr = null,
    decimal? RetentionIva = null,
    string? Conditions = null,
    string? Concept = null) : ICommand<InvoiceDto>;

public sealed record CancelInvoiceCommand(Guid Id, string Reason) : ICommand<InvoiceDto>;

public sealed record GetInvoicesQuery(Guid? ClientProjectId = null) : IQuery<IReadOnlyList<InvoiceDto>>;

public sealed record GetInvoiceQuery(Guid Id) : IQuery<InvoiceDetailDto>;

public sealed record GetBillingProfileQuery(Guid LeadId) : IQuery<BillingProfileDto?>;

public sealed record InvoiceDto(
    Guid Id,
    Guid ClientProjectId,
    Guid? PaymentReceiptId,
    string Status,
    string Type,
    string Series,
    int Folio,
    string? Uuid,
    string ReceiverRfc,
    string ReceiverName,
    string CfdiUse,
    string PaymentForm,
    decimal Subtotal,
    decimal Tax,
    decimal RetentionIsr,
    decimal RetentionIva,
    decimal Total,
    string? PacName,
    DateTimeOffset CreatedAt,
    DateTimeOffset? StampedAt,
    DateTimeOffset? CancelledAt);

public sealed record InvoiceDetailDto(
    InvoiceDto Invoice,
    string ItemsJson,
    string? Conditions,
    string? CancelReason,
    string? XmlContent,
    string? ErrorCode);

public sealed record BillingProfileDto(string Rfc, string LegalName, string TaxRegime, string PostalCode, string CfdiUse, string Email);

// ── Calculation ────────────────────────────────────────────────────────────

public sealed record InvoiceAmounts(decimal Subtotal, decimal Tax, decimal RetentionIsr, decimal RetentionIva, decimal Total);

public static class BillingCalculator
{
    public const decimal IvaRate = 0.16m;
    public const decimal IsrRetentionRate = 0.0125m;
    /// <summary>IVA retention for services paid by a moral person: two thirds of the transferred IVA.</summary>
    public const decimal IvaRetentionRate = 0.106667m;

    /// <summary>Moral persons (12-char RFC) retain ISR/IVA when paying a physical person's services.</summary>
    public static bool RetentionsApplyTo(string? receiverRfc) => (receiverRfc ?? string.Empty).Trim().Length == 12;

    /// <summary>The gross amount (what the client was charged) is split into subtotal + IVA; retentions are optional.</summary>
    public static InvoiceAmounts FromGross(decimal grossAmount, bool applyRetentions, decimal? isrOverride = null, decimal? ivaRetentionOverride = null)
    {
        var subtotal = Math.Round(grossAmount / (1 + IvaRate), 2);
        var tax = Math.Round(grossAmount - subtotal, 2);
        var isr = isrOverride ?? (applyRetentions ? Math.Round(subtotal * IsrRetentionRate, 2) : 0m);
        var ivaRetention = ivaRetentionOverride ?? (applyRetentions ? Math.Round(subtotal * IvaRetentionRate, 2) : 0m);
        var total = Math.Round(subtotal + tax - isr - ivaRetention, 2);
        return new InvoiceAmounts(subtotal, tax, isr, ivaRetention, total);
    }
}

// ── Repository ─────────────────────────────────────────────────────────────

public interface IBillingRepository
{
    Task<BillingProfile?> FindProfileAsync(Guid leadId, CancellationToken cancellationToken);
    Task AddProfileAsync(BillingProfile profile, CancellationToken cancellationToken);
    Task<int> NextInvoiceFolioAsync(string series, CancellationToken cancellationToken);
    Task AddInvoiceAsync(Invoice invoice, CancellationToken cancellationToken);
    Task<Invoice?> FindInvoiceAsync(Guid id, CancellationToken cancellationToken);
    Task<IReadOnlyList<Invoice>> GetInvoicesAsync(Guid? clientProjectId, CancellationToken cancellationToken);
    Task<bool> ReceiptHasInvoiceAsync(Guid receiptId, CancellationToken cancellationToken);
    Task SaveChangesAsync(CancellationToken cancellationToken);
}

public static class BillingError
{
    public static readonly Error IssuerNotConfigured = new("billing_issuer_not_configured", "The issuer fiscal data is missing in settings.");
    public static readonly Error ReceiptNotFound = new("payment_receipt_not_found", "The payment receipt was not found.");
    public static readonly Error ReceiptNotVerified = new("payment_receipt_not_verified", "Only verified receipts can be invoiced.");
    public static readonly Error AlreadyInvoiced = new("invoice_already_exists", "This payment receipt already has an invoice.");
    public static readonly Error InvoiceNotFound = new("invoice_not_found", "The invoice was not found.");
    public static readonly Error InvalidStatus = new("invoice_invalid_status", "The invoice is not in a state that allows this operation.");
    public static readonly Error PacFailed = new("invoice_pac_failed", "The stamping provider rejected the invoice.");
    public static readonly Error InvalidRfc = new("invalid_rfc", "The RFC format is not valid.");
}
