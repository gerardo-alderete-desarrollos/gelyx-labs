namespace GelyxLabs.Application.Features.ClientProjects;

using GelyxLabs.Application.Abstractions.Cqrs;
using GelyxLabs.Domain.Entities;
using GelyxLabs.Domain.Errors;

public sealed record FinalQuoteItemDto(string Concept, int Quantity, decimal UnitPrice);
public sealed record PaymentMilestoneDto(Guid Id, string Concept, decimal Percentage, decimal Amount, string TriggerType, string? TriggerStatus, DateTimeOffset? DueAt, string Status, DateTimeOffset? PaidAt, int SortOrder);

public sealed record SaveFinalQuoteCommand(Guid ClientProjectId, IReadOnlyList<FinalQuoteItemDto> Items, decimal TaxRate, decimal DepositAmount, string? Conditions, IReadOnlyList<PaymentPlanItemDto>? Plan = null, DateTimeOffset? EstimatedDeliveryAt = null) : ICommand<FinalQuoteDto>;
public sealed record SendFinalQuoteCommand(Guid QuoteId) : ICommand<FinalQuoteDto>;
public sealed record SignFinalQuoteCommand(Guid QuoteId, string? Ip = null, string? UserAgent = null) : ICommand<FinalQuoteDto>;
public sealed record GetFinalQuotesQuery(Guid ClientProjectId) : IQuery<IReadOnlyList<FinalQuoteDto>>;
public sealed record GetPublicQuoteQuery(string Token) : IQuery<PublicQuoteDto>;
public sealed record GetPublicContractQuery(string Token) : IQuery<PublicContractDto>;
public sealed record SignClientQuoteCommand(string Token, string Name, string Rfc, string? Email, string? Position, string? Ip, string? UserAgent, string? Code = null) : ICommand<PublicQuoteDto>;
public sealed record SendQuoteOtpCommand(string Token) : ICommand<bool>;
public sealed record RegisterReceiptCommand(string Token, decimal Amount, string? Reference, string? Link, Guid? MilestoneId = null) : ICommand<ReceiptDto>;
public sealed record GetReceiptsQuery(Guid ClientProjectId) : IQuery<IReadOnlyList<ReceiptDto>>;
public sealed record VerifyReceiptCommand(Guid Id, string Status) : ICommand<ReceiptDto>;
public sealed record GetMilestonesQuery(Guid ClientProjectId) : IQuery<IReadOnlyList<PaymentMilestoneDto>>;
public sealed record UpdateMilestoneStatusCommand(Guid Id, string Status, string? Reason = null) : ICommand<PaymentMilestoneDto>;

public sealed record FinalQuoteDto(
    Guid Id,
    Guid ClientProjectId,
    int Version,
    string Status,
    string ItemsJson,
    decimal Subtotal,
    decimal Tax,
    decimal Total,
    decimal DepositAmount,
    string? Conditions,
    string? DocumentHash,
    DateTimeOffset CreatedAt,
    DateTimeOffset? SentAt,
    IReadOnlyList<QuoteSignatureDto> Signatures,
    IReadOnlyList<PaymentMilestoneDto> Milestones,
    string? Folio = null,
    DateTimeOffset? EstimatedDeliveryAt = null);

public sealed record QuoteSignatureDto(Guid Id, string SignerType, string SignerName, string? SignerRfc, DateTimeOffset SignedAt, string DocumentHash);
public sealed record GetQuoteSignatureDocumentQuery(Guid Id) : IQuery<string>;
public sealed record RejectFinalQuoteCommand(string Token, string Reason) : ICommand<PublicQuoteDto>;

public sealed record PublicContractDto(string Html);

public sealed record PublicQuoteDto(
    string ProjectName,
    string Status,
    string ItemsJson,
    decimal Subtotal,
    decimal Tax,
    decimal Total,
    decimal DepositAmount,
    string? Conditions,
    string? DocumentHash,
    IReadOnlyList<QuoteSignatureDto> Signatures,
    bool CanClientSign,
    bool CanRegisterReceipt,
    IReadOnlyList<string> BankLines,
    IReadOnlyList<PaymentMilestoneDto> Milestones,
    bool CanClientReject = false,
    string? RejectionReason = null,
    DateTimeOffset? EstimatedDeliveryAt = null);

public sealed record ReceiptDto(Guid Id, Guid ClientProjectId, Guid? FinalQuoteId, Guid? MilestoneId, decimal Amount, string? Reference, string? Link, string Status, DateTimeOffset ReceivedAt, DateTimeOffset? VerifiedAt);

public interface IFinalQuotesRepository
{
    Task<ClientProject?> FindProjectAsync(Guid id, CancellationToken cancellationToken);
    Task<Lead?> FindLeadAsync(Guid id, CancellationToken cancellationToken);
    Task AddFinalQuoteAsync(FinalQuote quote, CancellationToken cancellationToken);
    Task<FinalQuote?> FindFinalQuoteAsync(Guid id, CancellationToken cancellationToken);
    Task<FinalQuote?> FindFinalQuoteByTokenAsync(string token, CancellationToken cancellationToken);
    Task<IReadOnlyList<FinalQuote>> GetFinalQuotesAsync(Guid projectId, CancellationToken cancellationToken);
    Task AddSignatureAsync(QuoteSignature signature, CancellationToken cancellationToken);
    Task<IReadOnlyList<QuoteSignature>> GetSignaturesAsync(Guid quoteId, CancellationToken cancellationToken);
    Task<QuoteSignature?> FindSignatureAsync(Guid id, CancellationToken cancellationToken);
    Task AddReceiptAsync(PaymentReceipt receipt, CancellationToken cancellationToken);
    Task<PaymentReceipt?> FindReceiptAsync(Guid id, CancellationToken cancellationToken);
    Task<IReadOnlyList<PaymentReceipt>> GetReceiptsAsync(Guid projectId, CancellationToken cancellationToken);
    Task<IReadOnlyList<PaymentMilestone>> GetMilestonesAsync(Guid projectId, CancellationToken cancellationToken);
    Task<IReadOnlyList<PaymentMilestone>> GetMilestonesForUpdateAsync(Guid projectId, CancellationToken cancellationToken);
    Task<IReadOnlyList<PaymentMilestone>> GetMilestonesDueAsync(DateTimeOffset now, CancellationToken cancellationToken);
    Task<IReadOnlyList<PaymentMilestone>> GetMilestonesByQuoteAsync(Guid quoteId, CancellationToken cancellationToken);
    Task<PaymentMilestone?> FindMilestoneAsync(Guid id, CancellationToken cancellationToken);
    Task AddMilestonesAsync(IEnumerable<PaymentMilestone> milestones, CancellationToken cancellationToken);
    Task RemoveMilestonesAsync(IEnumerable<PaymentMilestone> milestones, CancellationToken cancellationToken);
    Task SaveChangesAsync(CancellationToken cancellationToken);
    Task<string> NextQuoteFolioAsync(CancellationToken cancellationToken);
    Task<IReadOnlyList<FinalQuote>> GetSignedQuotesWithPendingReceiptAsync(CancellationToken cancellationToken);
}

public static class FinalQuotesError
{
    public static readonly Error QuoteNotFound = new("final_quote_not_found", "The final quote was not found.");
    public static readonly Error ProjectNotFound = new("client_project_not_found", "Client project was not found.");
    public static readonly Error EmptyItems = new("final_quote_empty", "The quote needs at least one item.");
    public static readonly Error NotSent = new("final_quote_not_sent", "The quote was not sent for signature yet.");
    public static readonly Error AlreadySignedByClient = new("final_quote_client_signed", "The client already signed this quote.");
    public static readonly Error ClientSignatureRequired = new("final_quote_client_signature_required", "The client must sign before GELYX Labs.");
    public static readonly Error AlreadySignedByGelyx = new("final_quote_gelyx_signed", "GELYX Labs already signed this quote.");
    public static readonly Error ReceiptNotFound = new("payment_receipt_not_found", "The payment receipt was not found.");
    public static readonly Error InvalidStatus = new("invalid_status", "The requested status is not valid.");
    public static readonly Error InvalidDeposit = new("invalid_deposit", "The deposit must be between 0 and the quote total.");
    public static readonly Error InvalidRfc = new("invalid_rfc", "The RFC format is not valid.");
    public static readonly Error InvalidAmount = new("invalid_amount", "The amount must be greater than zero.");
    public static readonly Error TokenExpired = new("final_quote_token_expired", "This link has expired.");
    public static readonly Error OtpRequired = new("otp_required", "Request the verification code sent to your email first.");
    public static readonly Error OtpExpired = new("otp_expired", "The verification code expired, request a new one.");
    public static readonly Error OtpInvalid = new("otp_invalid", "The verification code is not valid.");
    public static readonly Error OtpTooManyAttempts = new("otp_too_many_attempts", "Too many attempts, request a new code.");
    public static readonly Error MilestoneNotFound = new("payment_milestone_not_found", "The payment milestone was not found.");
    public static readonly Error InvalidPlan = new("payment_plan_invalid", "The payment plan is not valid.");
    public static readonly Error PlanLocked = new("payment_plan_locked", "The payment plan already has receipts and cannot be regenerated.");
    public static readonly Error NotSigned = new("final_quote_not_signed", "The quote must be signed by both parties before registering a receipt.");
    public static readonly Error PaymentProviderUnavailable = new("payment_provider_unavailable", "The payment provider is not available right now.");
}

public static class FinalQuoteStatuses
{
    public const string Draft = "draft";
    public const string Sent = "sent";
    public const string SignedByClient = "signed_by_client";
    public const string SignedBoth = "signed_both";
    public const string Superseded = "superseded";
}
