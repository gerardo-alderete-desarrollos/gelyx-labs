namespace GelyxLabs.Application.Features.Leads;

using GelyxLabs.Application.Abstractions.Cqrs;

public sealed record CreateLeadCommand(
    string Name,
    string Email,
    string? Phone,
    string? Company,
    string? Service,
    string? Budget,
    string Message,
    string? ProjectType = null,
    string? Timeline = null,
    string? PreferredContact = null,
    bool MeetingRequested = false,
    string? Source = null,
    LeadQuoteDto? Quote = null,
    bool PrivacyAccepted = false) : ICommand<LeadDto>;

public sealed record GetLeadsQuery(string? Status = null, string? Search = null, int Page = 1, int PageSize = 10) : IQuery<GelyxLabs.Application.PagedResult<LeadDto>>;
public sealed record GetLeadByIdQuery(Guid Id) : IQuery<LeadDto>;
public sealed record UpdateLeadCommand(
    Guid Id,
    string Status,
    string? Notes,
    string? MeetingStatus = null,
    DateTimeOffset? MeetingAt = null) : ICommand<LeadDto>;
public sealed record DeleteLeadCommand(Guid Id) : ICommand;
public sealed record RespondLeadCommand(
    Guid Id,
    string Channel,
    string? Subject,
    string? Body) : ICommand<LeadDto>;

public sealed record GetQuoteTemplateQuery(Guid Id) : IQuery<QuoteTemplateDto>;
public sealed record GetLeadResponseTemplateQuery(Guid Id) : IQuery<QuoteTemplateDto>;
public sealed record SendLeadBookingLinkCommand(Guid Id) : ICommand<LeadBookingLinkDto>;
public sealed record GetLeadActivitiesQuery(Guid LeadId) : IQuery<IReadOnlyList<LeadActivityDto>>;
public sealed record ExportLeadsQuery : IQuery<string>;
public sealed record ResendLeadQuoteCommand(Guid Id, string Channel) : ICommand<LeadDto>;

public sealed record LeadActivityDto(Guid Id, string Type, string Description, DateTimeOffset CreatedAt);

public sealed record QuoteItemDto(string Id, string Label, decimal Price);

public sealed record LeadQuoteDto(
    string? PackageId,
    string? PackageName,
    decimal BasePrice,
    IReadOnlyList<QuoteItemDto>? Extras,
    IReadOnlyList<string>? Scope,
    string? SupportPlanId,
    string? SupportPlanName,
    bool? AnnualSupport,
    decimal Subtotal,
    string? Currency = "MXN",
    DateTimeOffset? GeneratedAt = null);

public sealed record QuoteTemplateDto(string Subject, string BodyText, string? BookingUrl = null);

public sealed record LeadBookingLinkDto(
    string BookingUrl,
    string Subject,
    string BodyText,
    bool EmailSent,
    bool WhatsAppSent,
    string? EmailError = null,
    string? WhatsAppError = null,
    string? WhatsAppFallbackUrl = null);

public sealed record LeadDto(
    Guid Id,
    string Name,
    string Email,
    string? Phone,
    string? Company,
    string? Service,
    string? Budget,
    string Message,
    string Status,
    string? Notes,
    DateTimeOffset CreatedAt,
    DateTimeOffset? ContactedAt,
    DateTimeOffset? RespondedAt,
    string? ResponseChannel,
    string? ProjectType,
    string? Timeline,
    string? PreferredContact,
    bool MeetingRequested,
    DateTimeOffset? MeetingAt,
    string? MeetingStatus,
    string? Source,
    string? QuoteJson = null,
    decimal? QuoteTotal = null,
    string? ResponseSubject = null,
    string? ResponseBody = null,
    bool? WhatsAppSentByApi = null,
    string? WhatsAppFallbackUrl = null);

public interface ILeadsRepository
{
    Task<LeadDto> AddAsync(GelyxLabs.Domain.Entities.Lead lead, CancellationToken cancellationToken);
    Task<GelyxLabs.Application.PagedResult<LeadDto>> GetLeadsAsync(string? status, string? search, int page, int pageSize, CancellationToken cancellationToken);
    IAsyncEnumerable<LeadDto> ExportLeadsAsync(CancellationToken cancellationToken);
    Task<LeadDto?> GetLeadAsync(Guid id, CancellationToken cancellationToken);
    Task<GelyxLabs.Domain.Entities.Lead?> FindByIdAsync(Guid id, CancellationToken cancellationToken);
    Task SaveChangesAsync(CancellationToken cancellationToken);
    Task DeleteAsync(GelyxLabs.Domain.Entities.Lead lead, CancellationToken cancellationToken);
    Task AddActivityAsync(GelyxLabs.Domain.Entities.LeadActivity activity, CancellationToken cancellationToken);
    Task<IReadOnlyList<GelyxLabs.Domain.Entities.LeadActivity>> GetActivitiesAsync(Guid leadId, CancellationToken cancellationToken);
}

public static class LeadsError
{
    public static readonly GelyxLabs.Domain.Errors.Error NotFound =
        new("lead_not_found", "Lead was not found.");

    public static readonly GelyxLabs.Domain.Errors.Error AlreadyResponded =
        new("lead_already_responded", "This lead has already been responded to.");

    public static readonly GelyxLabs.Domain.Errors.Error NoQuote =
        new("lead_without_quote", "This lead has no quote selection to build a template from.");

    public static readonly GelyxLabs.Domain.Errors.Error NotResponded =
        new("lead_not_responded", "The quote has not been sent yet, nothing to resend.");

    public static readonly GelyxLabs.Domain.Errors.Error BookingUnavailable =
        new("lead_booking_unavailable", "A booking invitation could not be created for this lead.");

    public static readonly GelyxLabs.Domain.Errors.Error DeliveryFailed =
        new("lead_delivery_failed", "The message could not be delivered through any channel.");
}
