namespace GelyxLabs.Application.Features.ClientProjects;

using GelyxLabs.Application.Abstractions.Cqrs;
using GelyxLabs.Domain.Entities;
using GelyxLabs.Domain.Errors;

public sealed record CreateClientProjectCommand(Guid LeadId) : ICommand<ClientProjectDto>;
public sealed record GetClientProjectsQuery(int Page = 1, int PageSize = 10, string? Search = null, string? Status = null) : IQuery<GelyxLabs.Application.PagedResult<ClientProjectSummaryDto>>;
public sealed record GetClientProjectQuery(Guid Id) : IQuery<ClientProjectDto>;
public sealed record UpdateClientProjectStatusCommand(Guid Id, string Status) : ICommand<ClientProjectDto>;
public sealed record ReviewIntakeCommand(Guid ProjectId, bool Approve) : ICommand<ClientProjectDto>;
public sealed record UpdateIntakeItemCommand(Guid ItemId, string Status) : ICommand<IntakeItemDto>;
public sealed record GetIntakeByTokenQuery(string Token) : IQuery<PublicIntakeDto>;
public sealed record SaveIntakeItemCommand(string Token, Guid ItemId, string? Value) : ICommand<IntakeItemDto>;
public sealed record SubmitIntakeCommand(string Token) : ICommand<PublicIntakeDto>;

public sealed record IntakeItemDto(Guid Id, string Category, string Key, string Label, string? Value, string Status, bool IsRequired, int SortOrder);

public sealed record IntakeDto(
    Guid Id,
    string Token,
    string Status,
    string IntakeUrl,
    int RequiredTotal,
    int RequiredDone,
    DateTimeOffset? SubmittedAt,
    DateTimeOffset? ApprovedAt,
    IReadOnlyList<IntakeItemDto> Items);

public sealed record ClientProjectDto(
    Guid Id,
    Guid? LeadId,
    string Name,
    string Status,
    string? SupportPlanName,
    DateTimeOffset CreatedAt,
    DateTimeOffset? StartedAt,
    IntakeDto? Intake,
    string? Folio = null);

public sealed record ClientProjectSummaryDto(
    Guid Id,
    string Name,
    string Status,
    string? SupportPlanName,
    DateTimeOffset CreatedAt,
    int RequiredTotal,
    int RequiredDone,
    string IntakeStatus,
    string? Folio = null);

public sealed record PublicIntakeDto(string ProjectName, string Status, bool IsSubmitted, IReadOnlyList<IntakeItemDto> Items);

public interface IClientProjectsRepository
{
    Task<Lead?> FindLeadAsync(Guid id, CancellationToken cancellationToken);
    Task AddProjectAsync(ClientProject project, CancellationToken cancellationToken);
    Task<GelyxLabs.Application.PagedResult<ClientProject>> GetProjectsAsync(string? status, string? search, int page, int pageSize, CancellationToken cancellationToken);
    Task<ClientProject?> FindProjectAsync(Guid id, CancellationToken cancellationToken);
    Task AddIntakeAsync(ProjectIntake intake, CancellationToken cancellationToken);
    Task<ProjectIntake?> FindIntakeByProjectAsync(Guid projectId, CancellationToken cancellationToken);
    Task<ProjectIntake?> FindIntakeForUpdateAsync(Guid projectId, CancellationToken cancellationToken);
    Task<ProjectIntake?> FindIntakeByTokenAsync(string token, CancellationToken cancellationToken);
    Task AddIntakeItemsAsync(IEnumerable<ProjectIntakeItem> items, CancellationToken cancellationToken);
    Task<IReadOnlyList<ProjectIntakeItem>> GetIntakeItemsAsync(Guid intakeId, CancellationToken cancellationToken);
    Task<ProjectIntakeItem?> FindIntakeItemAsync(Guid id, CancellationToken cancellationToken);
    Task<IReadOnlyList<ProjectIntake>> GetPendingIntakesAsync(CancellationToken cancellationToken);
    Task<IReadOnlyList<ClientProject>> GetProjectsForLifecycleAsync(DateTimeOffset supportCutoff, CancellationToken cancellationToken);
    Task<string> NextProjectFolioAsync(CancellationToken cancellationToken);
    Task SaveChangesAsync(CancellationToken cancellationToken);
}

public static class ClientProjectsError
{
    public static readonly Error LeadNotFound = new("lead_not_found", "Lead was not found.");
    public static readonly Error ProjectNotFound = new("client_project_not_found", "Client project was not found.");
    public static readonly Error IntakeNotFound = new("intake_not_found", "The intake was not found.");
    public static readonly Error IntakeItemNotFound = new("intake_item_not_found", "The intake item was not found.");
    public static readonly Error IntakeClosed = new("intake_closed", "This intake was already submitted.");
    public static readonly Error RequiredPending = new("intake_required_pending", "Required intake items are still pending.");
    public static readonly Error InvalidStatus = new("invalid_status", "The requested status is not valid.");
    public static readonly Error IntakeTokenExpired = new("intake_token_expired", "This intake link has expired.");
}

public static class ClientProjectStatuses
{
    public static readonly string[] All = ["quoted", "accepted", "intake", "in_development", "first_review", "delivery", "done", "support", "no_support"];
    public static bool IsValid(string status) => All.Contains(status);
}

public static class IntakeItemStatuses
{
    public static readonly string[] All = ["pending", "received", "approved", "not_applicable"];
    public static bool IsValid(string status) => All.Contains(status);
}
