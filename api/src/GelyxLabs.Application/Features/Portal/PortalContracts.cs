namespace GelyxLabs.Application.Features.Portal;

using GelyxLabs.Application.Abstractions.Cqrs;
using GelyxLabs.Application.Features.ClientProjects;
using GelyxLabs.Domain.Errors;

public sealed record GetPortalMeQuery : IQuery<PortalMeDto>;
public sealed record InvitePortalUserCommand(Guid ClientProjectId) : ICommand<PortalInviteDto>;
public sealed record GetPortalAccessQuery(Guid ClientProjectId) : IQuery<PortalAccessDto>;
public sealed record RegisterPortalReceiptCommand(
    Guid ProjectId,
    Guid? MilestoneId,
    decimal Amount,
    string? Reference,
    string? Link,
    string? FileName,
    string? ContentType,
    byte[]? Content) : ICommand<ReceiptDto>;

public sealed record PortalMeDto(string Name, string Email, IReadOnlyList<PortalProjectDto> Projects);

public sealed record PortalMilestoneDto(Guid Id, string Concept, decimal Percentage, decimal Amount, string Status, DateTimeOffset? DueAt, DateTimeOffset? PaidAt);

public sealed record PortalProjectDto(
    Guid Id,
    string Name,
    string? Folio,
    string Status,
    DateTimeOffset CreatedAt,
    string? IntakeToken,
    string? QuoteToken,
    string? NpsToken,
    decimal? QuoteTotal,
    string? QuoteStatus,
    string? NpsStatus,
    IReadOnlyList<PortalMilestoneDto> Milestones);

public sealed record PortalInviteDto(string Email, bool UserCreated);

/// <summary>Whether the lead already has a portal account (and the client role).</summary>
public sealed record PortalAccessDto(string? Email, bool AccountExists, bool HasPortalRole);

public sealed record PortalAccountInfo(string Email, bool HasPortalRole);

public sealed record PortalUserInfo(string Email, string Name);

public interface IPortalRepository
{
    Task<PortalUserInfo?> FindUserAsync(Guid userId, CancellationToken cancellationToken);
    Task<IReadOnlyList<GelyxLabs.Domain.Entities.ClientProject>> GetProjectsForEmailAsync(string email, CancellationToken cancellationToken);
    Task<GelyxLabs.Domain.Entities.ProjectIntake?> FindIntakeAsync(Guid projectId, CancellationToken cancellationToken);
    Task<GelyxLabs.Domain.Entities.FinalQuote?> FindLatestFinalQuoteAsync(Guid projectId, CancellationToken cancellationToken);
    Task<GelyxLabs.Domain.Entities.NpsSurvey?> FindNpsAsync(Guid projectId, CancellationToken cancellationToken);
    Task EnsureClientRoleAsync(CancellationToken cancellationToken);
    Task<PortalAccountInfo?> FindAccountByEmailAsync(string email, CancellationToken cancellationToken);
}

public static class ClientPortalRole
{
    public const string Name = "Cliente";
}

public static class PortalError
{
    public static readonly Error Unauthorized = new("unauthorized", "Authentication is required.");
    public static readonly Error ProjectNotFound = new("client_project_not_found", "The client project was not found.");
    public static readonly Error LeadEmailRequired = new("lead_email_required", "The lead has no email address for the portal.");
    public static readonly Error UserCreateFailed = new("portal_user_create_failed", "The client user could not be created.");
}
