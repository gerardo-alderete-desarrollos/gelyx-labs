namespace GelyxLabs.Application.Features.GelyxAi;

using GelyxLabs.Application.Abstractions.Audit;
using GelyxLabs.Application.Abstractions.Cqrs;
using GelyxLabs.Application.Abstractions.Security;
using GelyxLabs.Domain.Common;
using GelyxLabs.Domain.Entities;

public sealed class GetAgentsHandler(IGelyxAiRepository repository, IWorkspaceContext workspace)
    : IQueryHandler<GetAgentsQuery, IReadOnlyList<AgentDto>>
{
    public async Task<Result<IReadOnlyList<AgentDto>>> Handle(GetAgentsQuery query, CancellationToken cancellationToken)
    {
        var workspaceId = await workspace.GetWorkspaceIdAsync(cancellationToken);
        var agents = await repository.GetAgentsAsync(workspaceId, cancellationToken);
        var result = new List<AgentDto>(agents.Count);
        foreach (var agent in agents)
        {
            var tools = await repository.GetEnabledToolKeysAsync(agent.Id, cancellationToken);
            result.Add(Map(agent, tools));
        }
        return Result.Success<IReadOnlyList<AgentDto>>(result);
    }

    internal static AgentDto Map(AgentConfig agent, IReadOnlyList<string> tools) =>
        new(agent.Id, agent.Key, agent.Name, agent.SystemPrompt, agent.Model, agent.Temperature,
            agent.MaxToolIterations, agent.IsActive, tools, agent.UpdatedAt);
}

public sealed class UpdateAgentHandler(IGelyxAiRepository repository, IWorkspaceContext workspace, IAuditLogger auditLogger)
    : ICommandHandler<UpdateAgentCommand, AgentDto>
{
    public async Task<Result<AgentDto>> Handle(UpdateAgentCommand command, CancellationToken cancellationToken)
    {
        var workspaceId = await workspace.GetWorkspaceIdAsync(cancellationToken);
        var agent = await repository.FindAgentAsync(workspaceId, command.Key, cancellationToken);
        if (agent is null) return Result.Failure<AgentDto>(GelyxAiError.AgentNotFound);

        agent.SystemPrompt = command.SystemPrompt.Trim();
        agent.Model = string.IsNullOrWhiteSpace(command.Model) ? null : command.Model.Trim();
        agent.Temperature = command.Temperature;
        agent.MaxToolIterations = command.MaxToolIterations;
        agent.UpdatedAt = DateTimeOffset.UtcNow;
        await repository.AddAgentVersionAsync(new AgentVersion
        {
            AgentConfigId = agent.Id,
            Version = await repository.NextAgentVersionAsync(agent.Id, cancellationToken),
            SystemPrompt = agent.SystemPrompt
        }, cancellationToken);
        if (command.Tools is not null)
            await repository.ReplaceAgentToolsAsync(agent.Id, command.Tools, cancellationToken);
        await repository.SaveChangesAsync(cancellationToken);
        await auditLogger.LogAsync("gelyx_ai.agent_updated", "agent_config", agent.Id.ToString(),
            new Dictionary<string, object?> { ["agent"] = agent.Key, ["model"] = agent.Model, ["tools"] = command.Tools }, cancellationToken);

        var tools = await repository.GetEnabledToolKeysAsync(agent.Id, cancellationToken);
        return Result.Success(GetAgentsHandler.Map(agent, tools));
    }
}

public sealed class SendChatMessageHandler(IGelyxAiRepository repository, IWorkspaceContext workspace, IAgentOrchestrator orchestrator, ICurrentUserService currentUser, IPermissionService permissionService)
    : ICommandHandler<SendChatMessageCommand, AgentReplyDto>
{
    public async Task<Result<AgentReplyDto>> Handle(SendChatMessageCommand command, CancellationToken cancellationToken)
    {
        var workspaceId = await workspace.GetWorkspaceIdAsync(cancellationToken);
        var agent = await repository.FindAgentAsync(workspaceId, command.AgentKey, cancellationToken);
        if (agent is null) return Result.Failure<AgentReplyDto>(GelyxAiError.AgentNotFound);

        Conversation? conversation = null;
        if (command.ConversationId is { } id)
            conversation = await repository.FindConversationAsync(id, workspaceId, cancellationToken);
        if (conversation is null)
        {
            conversation = new Conversation
            {
                WorkspaceId = workspaceId,
                AgentConfigId = agent.Id,
                Channel = "admin",
                Status = "active"
            };
            await repository.AddConversationAsync(conversation, cancellationToken);
            await repository.SaveChangesAsync(cancellationToken);
        }

        var permissions = currentUser.UserId is { } userId
            ? (await permissionService.GetPermissionsAsync(userId, cancellationToken)).ToHashSet(StringComparer.Ordinal)
            : [];
        return await orchestrator.RunAsync(
            new AgentRunRequest(workspaceId, command.AgentKey, conversation.Id, command.Message, currentUser.UserId, permissions, command.AllowWriteActions, command.ConfirmedExecutionIds),
            cancellationToken);
    }
}

public sealed class StartPublicChatHandler(IGelyxAiRepository repository, IWorkspaceContext workspace, IAgentOrchestrator orchestrator)
    : ICommandHandler<StartPublicChatCommand, PublicChatStream>
{
    public async Task<Result<PublicChatStream>> Handle(StartPublicChatCommand command, CancellationToken cancellationToken)
    {
        var message = command.Message.Trim();
        if (message.Length == 0) return Result.Failure<PublicChatStream>(GelyxAiError.EmptyMessage);
        var workspaceId = await workspace.GetWorkspaceIdAsync(cancellationToken);
        var agent = await repository.FindAgentAsync(workspaceId, GelyxAiAgentKeys.Commercial, cancellationToken);
        if (agent is null) return Result.Failure<PublicChatStream>(GelyxAiError.AgentNotFound);

        // The unguessable public token is the only way a visitor can continue a conversation.
        var conversation = string.IsNullOrWhiteSpace(command.Token)
            ? null
            : await repository.FindConversationByPublicTokenAsync(command.Token, cancellationToken);
        if (conversation is null || conversation.WorkspaceId != workspaceId)
        {
            conversation = new Conversation
            {
                WorkspaceId = workspaceId,
                AgentConfigId = agent.Id,
                Channel = "web",
                PublicToken = Convert.ToHexString(System.Security.Cryptography.RandomNumberGenerator.GetBytes(20)).ToLowerInvariant(),
                Status = "active"
            };
            await repository.AddConversationAsync(conversation, cancellationToken);
            await repository.SaveChangesAsync(cancellationToken);
        }

        // The visitor language only guides the reply; the model still follows the customer's own language.
        var languageHint = command.Language switch
        {
            "en" => "The visitor's interface is in English: reply in English unless they write in Spanish.",
            "es" => "La interfaz del visitante está en español: responde en español salvo que escriba en inglés.",
            _ => "Responde en el mismo idioma en que escribe el visitante (español o inglés)."
        };
        var events = orchestrator.RunStreamAsync(
            new AgentRunRequest(workspaceId, GelyxAiAgentKeys.Commercial, conversation.Id, message, null, SystemHint: languageHint),
            cancellationToken);
        return Result.Success(new PublicChatStream(conversation.Id, conversation.PublicToken!, events));
    }
}

public sealed class GetPublicChatHistoryHandler(IGelyxAiRepository repository, IWorkspaceContext workspace)
    : IQueryHandler<GetPublicChatHistoryQuery, PublicChatHistoryDto>
{
    public async Task<Result<PublicChatHistoryDto>> Handle(GetPublicChatHistoryQuery query, CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(query.Token)) return Result.Failure<PublicChatHistoryDto>(GelyxAiError.ConversationNotFound);
        var workspaceId = await workspace.GetWorkspaceIdAsync(cancellationToken);
        var conversation = await repository.FindConversationByPublicTokenAsync(query.Token, cancellationToken);
        if (conversation is null || conversation.WorkspaceId != workspaceId)
            return Result.Failure<PublicChatHistoryDto>(GelyxAiError.ConversationNotFound);
        var messages = await repository.GetMessagesAsync(conversation.Id, 100, cancellationToken);
        return Result.Success(new PublicChatHistoryDto(
            conversation.PublicToken!,
            conversation.Status,
            messages.Where(message => message.Role is "user" or "assistant")
                .Select(message => new PublicChatMessageDto(message.Role, message.Content, message.CreatedAt))
                .ToArray()));
    }
}

public sealed class GetConversationsHandler(IGelyxAiRepository repository, IWorkspaceContext workspace)
    : IQueryHandler<GetConversationsQuery, GelyxLabs.Application.PagedResult<ConversationSummaryDto>>
{
    public async Task<Result<GelyxLabs.Application.PagedResult<ConversationSummaryDto>>> Handle(GetConversationsQuery query, CancellationToken cancellationToken)
    {
        var workspaceId = await workspace.GetWorkspaceIdAsync(cancellationToken);
        var page = await repository.GetConversationsAsync(workspaceId, Math.Max(query.Page, 1), Math.Clamp(query.PageSize, 1, 100), cancellationToken);
        var items = new List<ConversationSummaryDto>(page.Items.Count);
        foreach (var conversation in page.Items)
        {
            var leadName = conversation.LeadId is { } leadId
                ? await repository.FindLeadNameAsync(leadId, cancellationToken)
                : null;
            var agentKey = await repository.FindAgentKeyAsync(conversation.AgentConfigId, cancellationToken) ?? "unknown";
            items.Add(new ConversationSummaryDto(conversation.Id, agentKey, conversation.Channel,
                conversation.Status, leadName, conversation.Summary, conversation.StartedAt, conversation.LastMessageAt));
        }
        return Result.Success(new GelyxLabs.Application.PagedResult<ConversationSummaryDto>(items, page.Total, page.Page, page.PageSize));
    }
}

public sealed class GetConversationHandler(IGelyxAiRepository repository, IWorkspaceContext workspace)
    : IQueryHandler<GetConversationQuery, ConversationDetailDto>
{
    public async Task<Result<ConversationDetailDto>> Handle(GetConversationQuery query, CancellationToken cancellationToken)
    {
        var workspaceId = await workspace.GetWorkspaceIdAsync(cancellationToken);
        var conversation = await repository.FindConversationAsync(query.Id, workspaceId, cancellationToken);
        if (conversation is null) return Result.Failure<ConversationDetailDto>(GelyxAiError.ConversationNotFound);
        var messages = await repository.GetMessagesAsync(conversation.Id, 200, cancellationToken);
        var agentKey = await repository.FindAgentKeyAsync(conversation.AgentConfigId, cancellationToken) ?? "unknown";
        return Result.Success(new ConversationDetailDto(conversation.Id, agentKey, conversation.Channel,
            conversation.Status, conversation.Summary,
            messages.Select(message => new ConversationMessageDto(message.Id, message.Role, message.Content, message.ToolName, message.CreatedAt)).ToArray()));
    }
}

public sealed class GetKnowledgeHandler(IGelyxAiRepository repository, IWorkspaceContext workspace)
    : IQueryHandler<GetKnowledgeQuery, IReadOnlyList<KnowledgeDocumentDto>>
{
    public async Task<Result<IReadOnlyList<KnowledgeDocumentDto>>> Handle(GetKnowledgeQuery query, CancellationToken cancellationToken)
    {
        var workspaceId = await workspace.GetWorkspaceIdAsync(cancellationToken);
        var documents = await repository.GetKnowledgeAsync(workspaceId, cancellationToken);
        var result = new List<KnowledgeDocumentDto>(documents.Count);
        foreach (var document in documents)
            result.Add(await MapAsync(document, cancellationToken));
        return Result.Success<IReadOnlyList<KnowledgeDocumentDto>>(result);
    }

    private async Task<KnowledgeDocumentDto> MapAsync(KnowledgeDocument document, CancellationToken cancellationToken) =>
        new(document.Id, document.Title, document.Source, document.Status, document.Version,
            await repository.CountChunksAsync(document.Id, cancellationToken), document.UpdatedAt);
}

public sealed class CreateKnowledgeHandler(IGelyxAiRepository repository, IWorkspaceContext workspace, IAuditLogger auditLogger)
    : ICommandHandler<CreateKnowledgeCommand, KnowledgeDocumentDto>
{
    public async Task<Result<KnowledgeDocumentDto>> Handle(CreateKnowledgeCommand command, CancellationToken cancellationToken)
    {
        var title = command.Title.Trim();
        var content = command.Content.Trim();
        if (title.Length == 0 || content.Length == 0) return Result.Failure<KnowledgeDocumentDto>(GelyxAiError.EmptyKnowledge);
        var workspaceId = await workspace.GetWorkspaceIdAsync(cancellationToken);
        var document = new KnowledgeDocument { WorkspaceId = workspaceId, Title = title, Source = "manual", Status = "active" };
        var chunks = KnowledgeChunker.Split(content)
            .Select((chunk, index) => new KnowledgeChunk { KnowledgeDocumentId = document.Id, ChunkIndex = index, Content = chunk, TokenCount = KnowledgeChunker.EstimateTokens(chunk) })
            .ToArray();
        await repository.AddKnowledgeAsync(document, chunks, cancellationToken);
        await repository.SaveChangesAsync(cancellationToken);
        await auditLogger.LogAsync("gelyx_ai.knowledge_created", "knowledge_document", document.Id.ToString(),
            new Dictionary<string, object?> { ["title"] = title, ["chunks"] = chunks.Length }, cancellationToken);
        return Result.Success(new KnowledgeDocumentDto(document.Id, document.Title, document.Source, document.Status, document.Version, chunks.Length, document.UpdatedAt));
    }
}

public sealed class ArchiveKnowledgeHandler(IGelyxAiRepository repository, IWorkspaceContext workspace, IAuditLogger auditLogger)
    : ICommandHandler<ArchiveKnowledgeCommand, KnowledgeDocumentDto>
{
    public async Task<Result<KnowledgeDocumentDto>> Handle(ArchiveKnowledgeCommand command, CancellationToken cancellationToken)
    {
        var workspaceId = await workspace.GetWorkspaceIdAsync(cancellationToken);
        var document = await repository.FindKnowledgeAsync(command.Id, workspaceId, cancellationToken);
        if (document is null) return Result.Failure<KnowledgeDocumentDto>(GelyxAiError.KnowledgeNotFound);
        document.Status = "archived";
        document.UpdatedAt = DateTimeOffset.UtcNow;
        await repository.SaveChangesAsync(cancellationToken);
        await auditLogger.LogAsync("gelyx_ai.knowledge_archived", "knowledge_document", document.Id.ToString(),
            new Dictionary<string, object?> { ["title"] = document.Title }, cancellationToken);
        return Result.Success(new KnowledgeDocumentDto(document.Id, document.Title, document.Source, document.Status, document.Version,
            await repository.CountChunksAsync(document.Id, cancellationToken), document.UpdatedAt));
    }
}

public sealed class GetAiMetricsHandler(IGelyxAiRepository repository, IWorkspaceContext workspace)
    : IQueryHandler<GetAiMetricsQuery, AiMetricsDto>
{
    public async Task<Result<AiMetricsDto>> Handle(GetAiMetricsQuery query, CancellationToken cancellationToken)
    {
        var workspaceId = await workspace.GetWorkspaceIdAsync(cancellationToken);
        var days = Math.Clamp(query.Days, 1, 90);
        return Result.Success(await repository.GetAiMetricsAsync(workspaceId, DateTimeOffset.UtcNow.AddDays(-days), cancellationToken));
    }
}

public sealed class GetFollowUpTasksHandler(IGelyxAiRepository repository, IWorkspaceContext workspace)
    : IQueryHandler<GetFollowUpTasksQuery, IReadOnlyList<FollowUpTaskDto>>
{
    public async Task<Result<IReadOnlyList<FollowUpTaskDto>>> Handle(GetFollowUpTasksQuery query, CancellationToken cancellationToken)
    {
        var workspaceId = await workspace.GetWorkspaceIdAsync(cancellationToken);
        var tasks = await repository.GetFollowUpTasksAsync(workspaceId, query.Status, cancellationToken);
        return Result.Success<IReadOnlyList<FollowUpTaskDto>>(tasks.Select(Map).ToArray());
    }

    internal static FollowUpTaskDto Map(FollowUpTask task) =>
        new(task.Id, task.Title, task.Notes, task.LeadId, task.Status, task.DueAt, task.CreatedAt, task.CompletedAt);
}

public sealed class CreateFollowUpTaskHandler(IGelyxAiRepository repository, IWorkspaceContext workspace, ICurrentUserService currentUser, IAuditLogger auditLogger)
    : ICommandHandler<CreateFollowUpTaskCommand, FollowUpTaskDto>
{
    public async Task<Result<FollowUpTaskDto>> Handle(CreateFollowUpTaskCommand command, CancellationToken cancellationToken)
    {
        var title = command.Title.Trim();
        if (title.Length == 0) return Result.Failure<FollowUpTaskDto>(GelyxAiError.InvalidArguments);
        var task = new FollowUpTask
        {
            WorkspaceId = await workspace.GetWorkspaceIdAsync(cancellationToken),
            Title = title,
            Notes = command.Notes?.Trim(),
            LeadId = command.LeadId,
            DueAt = command.DueAt,
            CreatedByUserId = currentUser.UserId
        };
        await repository.AddFollowUpTaskAsync(task, cancellationToken);
        await repository.SaveChangesAsync(cancellationToken);
        await auditLogger.LogAsync("gelyx_ai.followup_created", "follow_up_task", task.Id.ToString(),
            new Dictionary<string, object?> { ["title"] = task.Title, ["leadId"] = task.LeadId }, cancellationToken);
        return Result.Success(GetFollowUpTasksHandler.Map(task));
    }
}

public sealed class CompleteFollowUpTaskHandler(IGelyxAiRepository repository, IAuditLogger auditLogger)
    : ICommandHandler<CompleteFollowUpTaskCommand, FollowUpTaskDto>
{
    public async Task<Result<FollowUpTaskDto>> Handle(CompleteFollowUpTaskCommand command, CancellationToken cancellationToken)
    {
        var task = await repository.FindFollowUpTaskAsync(command.Id, cancellationToken);
        if (task is null) return Result.Failure<FollowUpTaskDto>(GelyxAiError.FollowUpTaskNotFound);
        task.Status = "done";
        task.CompletedAt = DateTimeOffset.UtcNow;
        await repository.SaveChangesAsync(cancellationToken);
        await auditLogger.LogAsync("gelyx_ai.followup_completed", "follow_up_task", task.Id.ToString(),
            new Dictionary<string, object?> { ["title"] = task.Title }, cancellationToken);
        return Result.Success(GetFollowUpTasksHandler.Map(task));
    }
}

/// <summary>Splits knowledge text into paragraph-aware chunks for retrieval.</summary>
public static class KnowledgeChunker
{
    public const int MaxChars = 1500;

    public static IReadOnlyList<string> Split(string content, int maxChars = MaxChars)
    {
        var paragraphs = content.Replace("\r\n", "\n").Split("\n\n", StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
        var chunks = new List<string>();
        var current = new System.Text.StringBuilder();
        foreach (var paragraph in paragraphs)
        {
            if (current.Length > 0 && current.Length + paragraph.Length + 2 > maxChars)
            {
                chunks.Add(current.ToString().Trim());
                current.Clear();
            }
            if (paragraph.Length > maxChars)
            {
                if (current.Length > 0) { chunks.Add(current.ToString().Trim()); current.Clear(); }
                for (var start = 0; start < paragraph.Length; start += maxChars)
                    chunks.Add(paragraph.Substring(start, Math.Min(maxChars, paragraph.Length - start)));
                continue;
            }
            if (current.Length > 0) current.Append("\n\n");
            current.Append(paragraph);
        }
        if (current.Length > 0) chunks.Add(current.ToString().Trim());
        return chunks;
    }

    public static int EstimateTokens(string text) => Math.Max(1, text.Length / 4);
}
