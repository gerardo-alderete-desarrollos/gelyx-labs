namespace GelyxLabs.Application.Features.ClientProjects;

using GelyxLabs.Application.Abstractions.Audit;
using GelyxLabs.Application.Abstractions.Cqrs;
using GelyxLabs.Application.Abstractions.Email;
using GelyxLabs.Application.Features.Leads;
using GelyxLabs.Domain.Common;
using GelyxLabs.Domain.Entities;
using Microsoft.Extensions.Configuration;

public sealed class CreateClientProjectHandler : ICommandHandler<CreateClientProjectCommand, ClientProjectDto>
{
    private readonly IClientProjectsRepository _repository;
    private readonly IAuditLogger _auditLogger;
    private readonly IConfiguration _configuration;

    public CreateClientProjectHandler(IClientProjectsRepository repository, IAuditLogger auditLogger, IConfiguration configuration)
    {
        _repository = repository;
        _auditLogger = auditLogger;
        _configuration = configuration;
    }

    public async Task<Result<ClientProjectDto>> Handle(CreateClientProjectCommand command, CancellationToken cancellationToken)
    {
        var lead = await _repository.FindLeadAsync(command.LeadId, cancellationToken);
        if (lead is null) return Result.Failure<ClientProjectDto>(ClientProjectsError.LeadNotFound);
        var quote = QuoteTemplateBuilder.ParseQuote(lead.QuoteJson);

        var project = new ClientProject
        {
            LeadId = lead.Id,
            Name = string.IsNullOrWhiteSpace(lead.Company) ? lead.Name : lead.Company,
            Status = "quoted",
            SupportPlanName = quote?.SupportPlanName,
            Folio = await _repository.NextProjectFolioAsync(cancellationToken)
        };
        await _repository.AddProjectAsync(project, cancellationToken);

        var intake = new ProjectIntake
        {
            ClientProjectId = project.Id,
            Token = IntakeTemplate.CreateToken(),
            TokenExpiresAt = DateTimeOffset.UtcNow.AddDays(60)
        };
        await _repository.AddIntakeAsync(intake, cancellationToken);
        await _repository.AddIntakeItemsAsync(IntakeTemplate.CreateItems(intake.Id), cancellationToken);
        await _repository.SaveChangesAsync(cancellationToken);
        await _auditLogger.LogAsync("client_project.created", "client_project", project.Id.ToString(),
            new Dictionary<string, object?> { ["projectId"] = project.Id, ["leadId"] = lead.Id }, cancellationToken);

        return Result.Success(await BuildDtoAsync(project, cancellationToken));
    }

    internal static string IntakeUrl(IConfiguration configuration, string token) =>
        $"{((configuration["Web:PublicBaseUrl"] ?? "https://gelyxs-labs.vercel.app").TrimEnd('/'))}/insumos/{token}";

    internal async Task<ClientProjectDto> BuildDtoAsync(ClientProject project, CancellationToken cancellationToken)
    {
        var intake = await _repository.FindIntakeByProjectAsync(project.Id, cancellationToken);
        IntakeDto? intakeDto = null;
        if (intake is not null)
        {
            var items = await _repository.GetIntakeItemsAsync(intake.Id, cancellationToken);
            var (total, done) = IntakeTemplate.Progress(items);
            intakeDto = new IntakeDto(intake.Id, intake.Token, intake.Status, IntakeUrl(_configuration, intake.Token), total, done,
                intake.SubmittedAt, intake.ApprovedAt, items.Select(MapItem).ToArray());
        }
        return new ClientProjectDto(project.Id, project.LeadId, project.Name, project.Status, project.SupportPlanName,
            project.CreatedAt, project.StartedAt, intakeDto, project.Folio);
    }

    internal static IntakeItemDto MapItem(ProjectIntakeItem item) =>
        new(item.Id, item.Category, item.Key, item.Label, item.Value, item.Status, item.IsRequired, item.SortOrder);
}

public sealed class GetClientProjectsHandler : IQueryHandler<GetClientProjectsQuery, GelyxLabs.Application.PagedResult<ClientProjectSummaryDto>>
{
    private readonly IClientProjectsRepository _repository;

    public GetClientProjectsHandler(IClientProjectsRepository repository) => _repository = repository;

    public async Task<Result<GelyxLabs.Application.PagedResult<ClientProjectSummaryDto>>> Handle(GetClientProjectsQuery query, CancellationToken cancellationToken)
    {
        var projects = await _repository.GetProjectsAsync(query.Status, query.Search, query.Page, query.PageSize, cancellationToken);
        var result = new List<ClientProjectSummaryDto>();
        foreach (var project in projects.Items)
        {
            var intake = await _repository.FindIntakeByProjectAsync(project.Id, cancellationToken);
            var (total, done) = (0, 0);
            if (intake is not null)
            {
                var items = await _repository.GetIntakeItemsAsync(intake.Id, cancellationToken);
                (total, done) = IntakeTemplate.Progress(items);
            }
            result.Add(new ClientProjectSummaryDto(project.Id, project.Name, project.Status, project.SupportPlanName,
                project.CreatedAt, total, done, intake?.Status ?? "none", project.Folio));
        }
        return Result.Success(GelyxLabs.Application.PagedResult<ClientProjectSummaryDto>.Of(result, projects.Total, projects.Page, projects.PageSize));
    }
}

public sealed class GetClientProjectHandler : IQueryHandler<GetClientProjectQuery, ClientProjectDto>
{
    private readonly IClientProjectsRepository _repository;
    private readonly IConfiguration _configuration;

    public GetClientProjectHandler(IClientProjectsRepository repository, IConfiguration configuration)
    {
        _repository = repository;
        _configuration = configuration;
    }

    public async Task<Result<ClientProjectDto>> Handle(GetClientProjectQuery query, CancellationToken cancellationToken)
    {
        var project = await _repository.FindProjectAsync(query.Id, cancellationToken);
        if (project is null) return Result.Failure<ClientProjectDto>(ClientProjectsError.ProjectNotFound);
        var intake = await _repository.FindIntakeByProjectAsync(project.Id, cancellationToken);
        IntakeDto? intakeDto = null;
        if (intake is not null)
        {
            var items = await _repository.GetIntakeItemsAsync(intake.Id, cancellationToken);
            var (total, done) = IntakeTemplate.Progress(items);
            intakeDto = new IntakeDto(intake.Id, intake.Token, intake.Status, CreateClientProjectHandler.IntakeUrl(_configuration, intake.Token),
                total, done, intake.SubmittedAt, intake.ApprovedAt, items.Select(CreateClientProjectHandler.MapItem).ToArray());
        }
        return Result.Success(new ClientProjectDto(project.Id, project.LeadId, project.Name, project.Status, project.SupportPlanName,
            project.CreatedAt, project.StartedAt, intakeDto, project.Folio));
    }
}

public sealed class UpdateClientProjectStatusHandler : ICommandHandler<UpdateClientProjectStatusCommand, ClientProjectDto>
{
    private readonly IClientProjectsRepository _repository;
    private readonly IFinalQuotesRepository _finalQuotes;
    private readonly IAuditLogger _auditLogger;
    private readonly IConfiguration _configuration;

    public UpdateClientProjectStatusHandler(IClientProjectsRepository repository, IFinalQuotesRepository finalQuotes, IAuditLogger auditLogger, IConfiguration configuration)
    {
        _repository = repository;
        _finalQuotes = finalQuotes;
        _auditLogger = auditLogger;
        _configuration = configuration;
    }

    public async Task<Result<ClientProjectDto>> Handle(UpdateClientProjectStatusCommand command, CancellationToken cancellationToken)
    {
        if (!ClientProjectStatuses.IsValid(command.Status)) return Result.Failure<ClientProjectDto>(ClientProjectsError.InvalidStatus);
        var project = await _repository.FindProjectAsync(command.Id, cancellationToken);
        if (project is null) return Result.Failure<ClientProjectDto>(ClientProjectsError.ProjectNotFound);
        project.Status = command.Status;
        if (command.Status != "quoted" && project.StartedAt is null) project.StartedAt = DateTimeOffset.UtcNow;
        if (command.Status == "done") project.CompletedAt ??= DateTimeOffset.UtcNow;
        await _repository.SaveChangesAsync(cancellationToken);
        await _auditLogger.LogAsync("client_project.updated", "client_project", project.Id.ToString(),
            new Dictionary<string, object?> { ["projectId"] = project.Id, ["status"] = project.Status }, cancellationToken);

        // A project status change makes the milestones triggered by it due.
        var milestones = await _finalQuotes.GetMilestonesForUpdateAsync(project.Id, cancellationToken);
        var triggered = milestones
            .Where(m => m.TriggerType == "status" && m.TriggerStatus == command.Status && m.Status == "pending")
            .ToArray();
        if (triggered.Length > 0)
        {
            var now = DateTimeOffset.UtcNow;
            foreach (var milestone in triggered)
            {
                milestone.Status = "due";
                milestone.DueAt ??= now;
            }
            await _finalQuotes.SaveChangesAsync(cancellationToken);
            await _auditLogger.LogAsync("payment_milestone.triggered", "client_project", project.Id.ToString(),
                new Dictionary<string, object?> { ["projectId"] = project.Id, ["status"] = command.Status, ["milestones"] = triggered.Length }, cancellationToken);
        }

        var intake = await _repository.FindIntakeByProjectAsync(project.Id, cancellationToken);
        IntakeDto? intakeDto = null;
        if (intake is not null)
        {
            var items = await _repository.GetIntakeItemsAsync(intake.Id, cancellationToken);
            var (total, done) = IntakeTemplate.Progress(items);
            intakeDto = new IntakeDto(intake.Id, intake.Token, intake.Status, CreateClientProjectHandler.IntakeUrl(_configuration, intake.Token),
                total, done, intake.SubmittedAt, intake.ApprovedAt, items.Select(CreateClientProjectHandler.MapItem).ToArray());
        }
        return Result.Success(new ClientProjectDto(project.Id, project.LeadId, project.Name, project.Status, project.SupportPlanName,
            project.CreatedAt, project.StartedAt, intakeDto, project.Folio));
    }
}

public sealed class ReviewIntakeHandler : ICommandHandler<ReviewIntakeCommand, ClientProjectDto>
{
    private readonly IClientProjectsRepository _repository;
    private readonly IProjectStatusAutomation _automation;
    private readonly IAuditLogger _auditLogger;
    private readonly IConfiguration _configuration;

    public ReviewIntakeHandler(IClientProjectsRepository repository, IProjectStatusAutomation automation, IAuditLogger auditLogger, IConfiguration configuration)
    {
        _repository = repository;
        _automation = automation;
        _auditLogger = auditLogger;
        _configuration = configuration;
    }

    public async Task<Result<ClientProjectDto>> Handle(ReviewIntakeCommand command, CancellationToken cancellationToken)
    {
        var project = await _repository.FindProjectAsync(command.ProjectId, cancellationToken);
        if (project is null) return Result.Failure<ClientProjectDto>(ClientProjectsError.ProjectNotFound);
        // Tracked on purpose: the review mutates the intake, so it must be persisted on save.
        var intake = await _repository.FindIntakeForUpdateAsync(project.Id, cancellationToken);
        if (intake is null) return Result.Failure<ClientProjectDto>(ClientProjectsError.IntakeNotFound);
        if (command.Approve) { intake.Status = "approved"; intake.ApprovedAt = DateTimeOffset.UtcNow; }
        else { intake.Status = "in_progress"; }
        await _repository.SaveChangesAsync(cancellationToken);
        await _auditLogger.LogAsync("intake.reviewed", "project_intake", intake.Id.ToString(),
            new Dictionary<string, object?> { ["intakeId"] = intake.Id, ["approved"] = command.Approve }, cancellationToken);
        if (command.Approve)
            await _automation.AdvanceAsync(project.Id, "intake_approved", cancellationToken);

        var items = await _repository.GetIntakeItemsAsync(intake.Id, cancellationToken);
        var (total, done) = IntakeTemplate.Progress(items);
        var intakeDto = new IntakeDto(intake.Id, intake.Token, intake.Status, CreateClientProjectHandler.IntakeUrl(_configuration, intake.Token),
            total, done, intake.SubmittedAt, intake.ApprovedAt, items.Select(CreateClientProjectHandler.MapItem).ToArray());
        return Result.Success(new ClientProjectDto(project.Id, project.LeadId, project.Name, project.Status, project.SupportPlanName,
            project.CreatedAt, project.StartedAt, intakeDto, project.Folio));
    }
}

public sealed class UpdateIntakeItemHandler : ICommandHandler<UpdateIntakeItemCommand, IntakeItemDto>
{
    private readonly IClientProjectsRepository _repository;

    public UpdateIntakeItemHandler(IClientProjectsRepository repository) => _repository = repository;

    public async Task<Result<IntakeItemDto>> Handle(UpdateIntakeItemCommand command, CancellationToken cancellationToken)
    {
        if (!IntakeItemStatuses.IsValid(command.Status)) return Result.Failure<IntakeItemDto>(ClientProjectsError.InvalidStatus);
        var item = await _repository.FindIntakeItemAsync(command.ItemId, cancellationToken);
        if (item is null) return Result.Failure<IntakeItemDto>(ClientProjectsError.IntakeItemNotFound);
        item.Status = command.Status;
        await _repository.SaveChangesAsync(cancellationToken);
        return Result.Success(CreateClientProjectHandler.MapItem(item));
    }
}

public sealed class GetIntakeByTokenHandler : IQueryHandler<GetIntakeByTokenQuery, PublicIntakeDto>
{
    private readonly IClientProjectsRepository _repository;

    public GetIntakeByTokenHandler(IClientProjectsRepository repository) => _repository = repository;

    public async Task<Result<PublicIntakeDto>> Handle(GetIntakeByTokenQuery query, CancellationToken cancellationToken)
    {
        var intake = await _repository.FindIntakeByTokenAsync(query.Token, cancellationToken);
        if (intake is null) return Result.Failure<PublicIntakeDto>(ClientProjectsError.IntakeNotFound);
        if (intake.TokenExpiresAt is not null && intake.TokenExpiresAt < DateTimeOffset.UtcNow) return Result.Failure<PublicIntakeDto>(ClientProjectsError.IntakeTokenExpired);
        var project = await _repository.FindProjectAsync(intake.ClientProjectId, cancellationToken);
        var items = await _repository.GetIntakeItemsAsync(intake.Id, cancellationToken);
        return Result.Success(new PublicIntakeDto(project?.Name ?? "Proyecto", intake.Status,
            intake.Status is "submitted" or "approved", items.Select(CreateClientProjectHandler.MapItem).ToArray()));
    }
}

public sealed class SaveIntakeItemHandler : ICommandHandler<SaveIntakeItemCommand, IntakeItemDto>
{
    private readonly IClientProjectsRepository _repository;

    public SaveIntakeItemHandler(IClientProjectsRepository repository) => _repository = repository;

    public async Task<Result<IntakeItemDto>> Handle(SaveIntakeItemCommand command, CancellationToken cancellationToken)
    {
        var intake = await _repository.FindIntakeByTokenAsync(command.Token, cancellationToken);
        if (intake is null) return Result.Failure<IntakeItemDto>(ClientProjectsError.IntakeNotFound);
        if (intake.TokenExpiresAt is not null && intake.TokenExpiresAt < DateTimeOffset.UtcNow) return Result.Failure<IntakeItemDto>(ClientProjectsError.IntakeTokenExpired);
        if (intake.Status is "submitted" or "approved") return Result.Failure<IntakeItemDto>(ClientProjectsError.IntakeClosed);
        var item = await _repository.FindIntakeItemAsync(command.ItemId, cancellationToken);
        if (item is null || item.IntakeId != intake.Id) return Result.Failure<IntakeItemDto>(ClientProjectsError.IntakeItemNotFound);

        item.Value = command.Value?.Trim();
        item.Status = string.IsNullOrWhiteSpace(item.Value) ? "pending" : "received";
        if (intake.Status == "pending") intake.Status = "in_progress";
        await _repository.SaveChangesAsync(cancellationToken);
        return Result.Success(CreateClientProjectHandler.MapItem(item));
    }
}

public sealed class SubmitIntakeHandler : ICommandHandler<SubmitIntakeCommand, PublicIntakeDto>
{
    private readonly IClientProjectsRepository _repository;
    private readonly IEmailQueue _emailQueue;
    private readonly IConfiguration _configuration;

    public SubmitIntakeHandler(IClientProjectsRepository repository, IEmailQueue emailQueue, IConfiguration configuration)
    {
        _repository = repository;
        _emailQueue = emailQueue;
        _configuration = configuration;
    }

    public async Task<Result<PublicIntakeDto>> Handle(SubmitIntakeCommand command, CancellationToken cancellationToken)
    {
        var intake = await _repository.FindIntakeByTokenAsync(command.Token, cancellationToken);
        if (intake is null) return Result.Failure<PublicIntakeDto>(ClientProjectsError.IntakeNotFound);
        if (intake.TokenExpiresAt is not null && intake.TokenExpiresAt < DateTimeOffset.UtcNow) return Result.Failure<PublicIntakeDto>(ClientProjectsError.IntakeTokenExpired);
        if (intake.Status is "submitted" or "approved") return Result.Failure<PublicIntakeDto>(ClientProjectsError.IntakeClosed);
        var items = await _repository.GetIntakeItemsAsync(intake.Id, cancellationToken);
        var (_, done) = IntakeTemplate.Progress(items);
        var required = items.Count(i => i.IsRequired);
        if (done < required) return Result.Failure<PublicIntakeDto>(ClientProjectsError.RequiredPending);

        intake.Status = "submitted";
        intake.SubmittedAt = DateTimeOffset.UtcNow;
        await _repository.SaveChangesAsync(cancellationToken);
        var project = await _repository.FindProjectAsync(intake.ClientProjectId, cancellationToken);
        var notifyTo = _configuration["Leads:NotifyEmail"];
        if (!string.IsNullOrWhiteSpace(notifyTo))
        {
            var html = EmailLayout.Wrap(
                "Insumos enviados por el cliente",
                $"""
                <p><strong>Proyecto:</strong> {System.Net.WebUtility.HtmlEncode(project?.Name ?? "Proyecto")}</p>
                <p>El cliente terminó de enviar sus insumos. Revísalos y apruébalos en el panel.</p>
                """);
            await _emailQueue.EnqueueAsync(new EmailMessage(notifyTo, $"Insumos enviados: {project?.Name ?? "Proyecto"}", html, "es"), cancellationToken);
        }
        return Result.Success(new PublicIntakeDto(project?.Name ?? "Proyecto", intake.Status, true,
            items.Select(CreateClientProjectHandler.MapItem).ToArray()));
    }
}
