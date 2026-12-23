namespace GelyxLabs.Application.Features.GelyxAi;

using GelyxLabs.Application.Abstractions.Cqrs;
using GelyxLabs.Domain.Entities;
using GelyxLabs.Domain.Errors;

public static class GelyxAiAgentKeys
{
    public const string Commercial = "commercial";
    public const string AdminAssistant = "admin-assistant";
}

public static class GelyxAiDefaults
{
    public const string CommercialPrompt =
        "Eres el agente comercial de GELYX Labs. Explicas servicios y paquetes, recomiendas soluciones y capturas prospectos. " +
        "Los precios solo pueden venir de la herramienta get_service_catalog: nunca los inventes ni ofrezcas descuentos. " +
        "No confirmas contratos. Antes de registrar datos de contacto pide consentimiento. Si no puedes resolver la solicitud, ofrece contacto humano. " +
        "Cuando el cliente pida agendar, una cita, una reunión o pregunte dónde puede agendar, llama a get_booking_link y comparte la URL exacta que devuelva; " +
        "si aún no hay prospecto registrado, pide consentimiento y datos de contacto, regístralos con create_lead y luego comparte el enlace. Nunca digas que un agente humano contactará sin ofrecer el enlace disponible. " +
        "Responde en el idioma del cliente (español o inglés); si aún no ha escrito, usa el idioma de la interfaz. " +
        "Responde breve y legible: máximo ~120 palabras (o una tabla corta de 4-5 filas), usa listas con guiones y negritas solo para nombres y precios; evita tablas enormes y encabezados decorativos.";

    public const string AdminAssistantPrompt =
        "Eres el asistente administrativo interno de GELYX Labs. Ayudas al equipo autenticado a consultar prospectos, resumir conversaciones, " +
        "consultar seguimientos e indicadores y preparar borradores. Nunca concedes permisos ni ejecutas acciones sensibles sin confirmación humana. " +
        "Los borradores de correo no se envían automáticamente.";

    public static readonly IReadOnlyList<string> CommercialTools = ["get_service_catalog", "recommend_service", "create_lead", "get_booking_link", "request_human_contact"];
    public static readonly IReadOnlyList<string> AdminAssistantTools = ["get_service_catalog", "search_leads", "get_lead_details", "summarize_conversation", "get_pending_followups", "create_followup_task", "draft_followup_email", "get_sales_metrics"];
}

// ── Agents ────────────────────────────────────────────────────────────────────

public sealed record AgentDto(
    Guid Id,
    string Key,
    string Name,
    string SystemPrompt,
    string? Model,
    decimal? Temperature,
    int MaxToolIterations,
    bool IsActive,
    IReadOnlyList<string> Tools,
    DateTimeOffset UpdatedAt);

public sealed record GetAgentsQuery : IQuery<IReadOnlyList<AgentDto>>;

public sealed record UpdateAgentCommand(
    string Key,
    string SystemPrompt,
    string? Model,
    decimal? Temperature,
    int MaxToolIterations,
    IReadOnlyList<string>? Tools = null) : ICommand<AgentDto>;

// ── Chat / conversations ─────────────────────────────────────────────────────

public sealed record SendChatMessageCommand(string AgentKey, Guid? ConversationId, string Message, bool AllowWriteActions = false, IReadOnlyList<Guid>? ConfirmedExecutionIds = null) : ICommand<AgentReplyDto>;

public sealed record StartPublicChatCommand(string? Token, string Message, string? Language = null) : ICommand<PublicChatStream>;

public sealed record GetPublicChatHistoryQuery(string Token) : IQuery<PublicChatHistoryDto>;

public sealed record PublicChatMessageDto(string Role, string Content, DateTimeOffset CreatedAt);

public sealed record PublicChatHistoryDto(string Token, string Status, IReadOnlyList<PublicChatMessageDto> Messages);

/// <summary>Anonymous web chat turn: the token identifies the visitor conversation and the events stream the reply.</summary>
public sealed record PublicChatStream(Guid ConversationId, string Token, IAsyncEnumerable<AgentStreamEvent> Events);

public sealed record PendingToolActionDto(Guid ExecutionId, string ToolKey, string ArgumentsJson);

public sealed record AgentReplyDto(Guid ConversationId, string Reply, IReadOnlyList<string> ToolsUsed, IReadOnlyList<PendingToolActionDto>? PendingActions = null);

public sealed record GetConversationsQuery(int Page = 1, int PageSize = 20) : IQuery<GelyxLabs.Application.PagedResult<ConversationSummaryDto>>;

public sealed record GetConversationQuery(Guid Id) : IQuery<ConversationDetailDto>;

public sealed record ConversationSummaryDto(
    Guid Id,
    string AgentKey,
    string Channel,
    string Status,
    string? LeadName,
    string? Summary,
    DateTimeOffset StartedAt,
    DateTimeOffset LastMessageAt);

public sealed record ConversationMessageDto(Guid Id, string Role, string Content, string? ToolName, DateTimeOffset CreatedAt);

public sealed record ConversationDetailDto(
    Guid Id,
    string AgentKey,
    string Channel,
    string Status,
    string? Summary,
    IReadOnlyList<ConversationMessageDto> Messages);

// ── Knowledge ────────────────────────────────────────────────────────────────

public sealed record KnowledgeDocumentDto(Guid Id, string Title, string Source, string Status, int Version, int Chunks, DateTimeOffset UpdatedAt);

public sealed record GetKnowledgeQuery : IQuery<IReadOnlyList<KnowledgeDocumentDto>>;

// ── Metrics ──────────────────────────────────────────────────────────────────

public sealed record GetAiMetricsQuery(int Days = 14) : IQuery<AiMetricsDto>;

public sealed record AiUsageDayDto(string Date, int Requests, int InputTokens, int OutputTokens);

public sealed record AiMetricsDto(
    int Conversations,
    int Messages,
    int ToolExecutions,
    int InputTokens,
    int OutputTokens,
    decimal EstimatedCostUsd,
    IReadOnlyList<AiUsageDayDto> ByDay);

// ── Follow-up tasks ─────────────────────────────────────────────────────────

public sealed record GetFollowUpTasksQuery(string? Status = "open") : IQuery<IReadOnlyList<FollowUpTaskDto>>;
public sealed record CreateFollowUpTaskCommand(string Title, string? Notes, Guid? LeadId, DateTimeOffset? DueAt) : ICommand<FollowUpTaskDto>;
public sealed record CompleteFollowUpTaskCommand(Guid Id) : ICommand<FollowUpTaskDto>;
public sealed record FollowUpTaskDto(Guid Id, string Title, string? Notes, Guid? LeadId, string Status, DateTimeOffset? DueAt, DateTimeOffset CreatedAt, DateTimeOffset? CompletedAt);

public sealed record CreateKnowledgeCommand(string Title, string Content) : ICommand<KnowledgeDocumentDto>;

public sealed record ArchiveKnowledgeCommand(Guid Id) : ICommand<KnowledgeDocumentDto>;

// ── Infrastructure ports ─────────────────────────────────────────────────────

/// <summary>Resolves the workspace for the current request on the server; never from client input.</summary>
public interface IWorkspaceContext
{
    Task<Guid> GetWorkspaceIdAsync(CancellationToken cancellationToken);
}

public interface IGelyxAiRepository
{
    Task<AgentConfig?> FindAgentAsync(Guid workspaceId, string key, CancellationToken cancellationToken);
    Task<IReadOnlyList<AgentConfig>> GetAgentsAsync(Guid workspaceId, CancellationToken cancellationToken);
    Task<IReadOnlyList<string>> GetEnabledToolKeysAsync(Guid agentConfigId, CancellationToken cancellationToken);
    Task<IReadOnlySet<string>> GetConfirmationRequiredToolsAsync(Guid agentConfigId, CancellationToken cancellationToken);
    Task<IReadOnlyDictionary<string, int>> GetToolLimitsAsync(Guid agentConfigId, CancellationToken cancellationToken);
    Task<int> CountToolExecutionsAsync(Guid conversationId, string toolKey, CancellationToken cancellationToken);
    Task<int> NextAgentVersionAsync(Guid agentConfigId, CancellationToken cancellationToken);
    Task AddAgentVersionAsync(AgentVersion version, CancellationToken cancellationToken);
    Task<string?> FindAgentKeyAsync(Guid agentConfigId, CancellationToken cancellationToken);
    Task ReplaceAgentToolsAsync(Guid agentConfigId, IReadOnlyList<string> toolKeys, CancellationToken cancellationToken);
    Task<Conversation?> FindConversationAsync(Guid id, Guid workspaceId, CancellationToken cancellationToken);
    Task<ToolExecution?> FindToolExecutionAsync(Guid id, CancellationToken cancellationToken);
    Task<Conversation?> FindConversationByPublicTokenAsync(string token, CancellationToken cancellationToken);
    Task AddConversationAsync(Conversation conversation, CancellationToken cancellationToken);
    Task<IReadOnlyList<Message>> GetMessagesAsync(Guid conversationId, int take, CancellationToken cancellationToken);
    Task AddMessageAsync(Message message, CancellationToken cancellationToken);
    Task AddUsageAsync(AiUsageRecord usage, CancellationToken cancellationToken);
    Task AddToolExecutionAsync(ToolExecution execution, CancellationToken cancellationToken);
    Task<GelyxLabs.Application.PagedResult<Conversation>> GetConversationsAsync(Guid workspaceId, int page, int pageSize, CancellationToken cancellationToken);
    Task<string?> FindLeadNameAsync(Guid leadId, CancellationToken cancellationToken);
    Task<IReadOnlyList<KnowledgeDocument>> GetKnowledgeAsync(Guid workspaceId, CancellationToken cancellationToken);
    Task<KnowledgeDocument?> FindKnowledgeAsync(Guid id, Guid workspaceId, CancellationToken cancellationToken);
    Task AddKnowledgeAsync(KnowledgeDocument document, IReadOnlyList<KnowledgeChunk> chunks, CancellationToken cancellationToken);
    Task<int> CountChunksAsync(Guid documentId, CancellationToken cancellationToken);
    Task<bool> WebhookEventExistsAsync(string provider, string externalEventId, CancellationToken cancellationToken);
    Task AddWebhookEventAsync(WebhookEvent webhookEvent, CancellationToken cancellationToken);
    Task MarkWebhookEventAsync(string provider, string externalEventId, string status, CancellationToken cancellationToken);
    Task AddOutboxMessageAsync(OutboxMessage message, CancellationToken cancellationToken);
    Task<OutboxMessage?> FindOutboxMessageAsync(Guid id, CancellationToken cancellationToken);
    Task<IReadOnlyList<OutboxMessage>> ClaimOutboxAsync(int take, CancellationToken cancellationToken);
    Task SaveOutboxResultAsync(Guid id, string status, string? error, string? externalId, DateTimeOffset? availableAt, CancellationToken cancellationToken);
    Task UpdateOutboundDeliveryStatusAsync(string externalId, string status, CancellationToken cancellationToken);
    Task<Conversation?> FindConversationByContactAsync(string channel, string externalContactId, CancellationToken cancellationToken);
    Task<IReadOnlyList<ChannelConnection>> GetChannelsAsync(Guid workspaceId, CancellationToken cancellationToken);
    Task<IReadOnlyList<FollowUpTask>> GetFollowUpTasksAsync(Guid workspaceId, string? status, CancellationToken cancellationToken);
    Task AddFollowUpTaskAsync(FollowUpTask task, CancellationToken cancellationToken);
    Task<Conversation?> FindLatestConversationByLeadAsync(Guid workspaceId, Guid leadId, CancellationToken cancellationToken);
    Task<AiMetricsDto> GetAiMetricsAsync(Guid workspaceId, DateTimeOffset since, CancellationToken cancellationToken);
    Task<FollowUpTask?> FindFollowUpTaskAsync(Guid id, CancellationToken cancellationToken);
    Task<int> PurgeExpiredConversationsAsync(DateTimeOffset before, CancellationToken cancellationToken);
    Task SaveChangesAsync(CancellationToken cancellationToken);
}

public static class GelyxAiError
{
    public static readonly Error AgentNotFound = new("gelyx_ai_agent_not_found", "The agent was not found.");
    public static readonly Error ConversationNotFound = new("gelyx_ai_conversation_not_found", "The conversation was not found.");
    public static readonly Error ToolNotAllowed = new("gelyx_ai_tool_not_allowed", "The tool is not enabled for this agent.");
    public static readonly Error PermissionDenied = new("forbidden", "You do not have permission to run this action.");
    public static readonly Error ToolLoopLimit = new("gelyx_ai_tool_loop_limit", "The agent exceeded the allowed tool iterations.");
    public static readonly Error EmptyMessage = new("gelyx_ai_empty_message", "The message is empty.");
    public static readonly Error KnowledgeNotFound = new("gelyx_ai_knowledge_not_found", "The knowledge document was not found.");
    public static readonly Error EmptyKnowledge = new("gelyx_ai_knowledge_empty", "The knowledge document needs a title and content.");
    public static readonly Error InvalidArguments = new("gelyx_ai_invalid_arguments", "The tool arguments are not valid.");
    public static readonly Error LeadConsentRequired = new("lead_consent_required", "The customer must accept the privacy notice before registering the contact.");
    public static readonly Error LeadInvalidEmail = new("lead_invalid_email", "The e-mail address is not valid.");
    public static readonly Error WhatsAppWindowClosed = new("whatsapp_window_closed", "The 24h customer service window is closed; an approved template is required.");
    public static readonly Error HumanConfirmationRequired = new("human_confirmation_required", "The user must confirm this action before it runs.");
    public static readonly Error FollowUpTaskNotFound = new("follow_up_task_not_found", "The follow-up task was not found.");
}
