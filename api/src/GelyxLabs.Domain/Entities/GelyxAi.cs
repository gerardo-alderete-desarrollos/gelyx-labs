namespace GelyxLabs.Domain.Entities;

/// <summary>Multi-tenant space for Gelyx AI. The first version only uses the Gelyx Labs workspace.</summary>
public class Workspace
{
    public Guid Id { get; set; } = Guid.NewGuid();

    public string Slug { get; set; } = string.Empty;

    public string Name { get; set; } = string.Empty;

    public bool IsActive { get; set; } = true;

    public DateTimeOffset CreatedAt { get; set; } = DateTimeOffset.UtcNow;
}

/// <summary>Current configuration of an agent (commercial or admin assistant).</summary>
public class AgentConfig
{
    public Guid Id { get; set; } = Guid.NewGuid();

    public Guid WorkspaceId { get; set; }

    /// <summary>commercial | admin-assistant</summary>
    public string Key { get; set; } = string.Empty;

    public string Name { get; set; } = string.Empty;

    public string SystemPrompt { get; set; } = string.Empty;

    /// <summary>Null uses the provider default model.</summary>
    public string? Model { get; set; }

    public decimal? Temperature { get; set; }

    /// <summary>Hard cap for the function-calling loop of one request.</summary>
    public int MaxToolIterations { get; set; } = 5;

    public bool IsActive { get; set; } = true;

    public DateTimeOffset CreatedAt { get; set; } = DateTimeOffset.UtcNow;

    public DateTimeOffset UpdatedAt { get; set; } = DateTimeOffset.UtcNow;
}

/// <summary>Immutable history of published agent instructions.</summary>
public class AgentVersion
{
    public Guid Id { get; set; } = Guid.NewGuid();

    public Guid AgentConfigId { get; set; }

    public int Version { get; set; } = 1;

    public string SystemPrompt { get; set; } = string.Empty;

    public DateTimeOffset PublishedAt { get; set; } = DateTimeOffset.UtcNow;

    public Guid? PublishedByUserId { get; set; }
}

/// <summary>A tool enabled for an agent, with its execution limits.</summary>
public class AgentTool
{
    public Guid Id { get; set; } = Guid.NewGuid();

    public Guid AgentConfigId { get; set; }

    public string ToolKey { get; set; } = string.Empty;

    public bool IsEnabled { get; set; } = true;

    public bool RequiresConfirmation { get; set; }

    public int MaxCallsPerConversation { get; set; } = 10;
}

/// <summary>A conversation thread per channel and actor.</summary>
public class Conversation
{
    public Guid Id { get; set; } = Guid.NewGuid();

    public Guid WorkspaceId { get; set; }

    public Guid AgentConfigId { get; set; }

    /// <summary>web | whatsapp | admin</summary>
    public string Channel { get; set; } = "web";

    public Guid? LeadId { get; set; }

    /// <summary>Normalized phone for WhatsApp or an anonymous web session id.</summary>
    public string? ExternalContactId { get; set; }

    /// <summary>Unguessable token for anonymous web chat visitors (null for internal channels).</summary>
    public string? PublicToken { get; set; }

    /// <summary>active | waiting_human | closed</summary>
    public string Status { get; set; } = "active";

    public string? Summary { get; set; }

    public DateTimeOffset StartedAt { get; set; } = DateTimeOffset.UtcNow;

    public DateTimeOffset LastMessageAt { get; set; } = DateTimeOffset.UtcNow;

    /// <summary>Last message received from the customer; the WhatsApp 24h service window starts here.</summary>
    public DateTimeOffset? LastInboundAt { get; set; }

    public DateTimeOffset? ClosedAt { get; set; }

    public bool IsArchived { get; set; }
}

/// <summary>A single message in a conversation.</summary>
public class Message
{
    public Guid Id { get; set; } = Guid.NewGuid();

    public Guid ConversationId { get; set; }

    /// <summary>user | assistant | system | tool</summary>
    public string Role { get; set; } = "user";

    public string Content { get; set; } = string.Empty;

    public string? ToolName { get; set; }

    /// <summary>Redacted tool payload, never raw secrets.</summary>
    public string? ToolPayloadJson { get; set; }

    /// <summary>Provider message id (e.g. WhatsApp) used for deduplication.</summary>
    public string? ProviderMessageId { get; set; }

    public int? InputTokens { get; set; }

    public int? OutputTokens { get; set; }

    public DateTimeOffset CreatedAt { get; set; } = DateTimeOffset.UtcNow;
}

/// <summary>Measured AI consumption per request.</summary>
public class AiUsageRecord
{
    public Guid Id { get; set; } = Guid.NewGuid();

    public Guid WorkspaceId { get; set; }

    public Guid? ConversationId { get; set; }

    public Guid? AgentConfigId { get; set; }

    public string Provider { get; set; } = string.Empty;

    public string Model { get; set; } = string.Empty;

    public int InputTokens { get; set; }

    public int OutputTokens { get; set; }

    public long DurationMs { get; set; }

    public decimal EstimatedCostUsd { get; set; }

    public DateTimeOffset CreatedAt { get; set; } = DateTimeOffset.UtcNow;
}

/// <summary>Audit trail of every tool invocation.</summary>
public class ToolExecution
{
    public Guid Id { get; set; } = Guid.NewGuid();

    public Guid ConversationId { get; set; }

    public string ToolKey { get; set; } = string.Empty;

    /// <summary>Redacted arguments.</summary>
    public string ArgumentsJson { get; set; } = "{}";

    /// <summary>Redacted result.</summary>
    public string? ResultJson { get; set; }

    /// <summary>success | error | denied | timeout</summary>
    public string Status { get; set; } = "success";

    public string? ErrorCode { get; set; }

    public long DurationMs { get; set; }

    public DateTimeOffset CreatedAt { get; set; } = DateTimeOffset.UtcNow;
}

/// <summary>Administrable knowledge document for retrieval augmentation.</summary>
public class KnowledgeDocument
{
    public Guid Id { get; set; } = Guid.NewGuid();

    public Guid WorkspaceId { get; set; }

    public string Title { get; set; } = string.Empty;

    /// <summary>manual | file</summary>
    public string Source { get; set; } = "manual";

    public string? MimeType { get; set; }

    public Guid? StoredFileId { get; set; }

    /// <summary>active | archived | processing | error</summary>
    public string Status { get; set; } = "active";

    public int Version { get; set; } = 1;

    public DateTimeOffset CreatedAt { get; set; } = DateTimeOffset.UtcNow;

    public DateTimeOffset UpdatedAt { get; set; } = DateTimeOffset.UtcNow;
}

/// <summary>Indexed fragment of a knowledge document.</summary>
public class KnowledgeChunk
{
    public Guid Id { get; set; } = Guid.NewGuid();

    public Guid KnowledgeDocumentId { get; set; }

    public int ChunkIndex { get; set; }

    public string Content { get; set; } = string.Empty;

    public int? TokenCount { get; set; }

    public DateTimeOffset CreatedAt { get; set; } = DateTimeOffset.UtcNow;
}

/// <summary>External channel connected to a workspace (WhatsApp, web).</summary>
public class ChannelConnection
{
    public Guid Id { get; set; } = Guid.NewGuid();

    public Guid WorkspaceId { get; set; }

    /// <summary>whatsapp | web</summary>
    public string Kind { get; set; } = "web";

    public string DisplayName { get; set; } = string.Empty;

    /// <summary>External identifier (e.g. WhatsApp phone number id). Never secrets.</summary>
    public string? ExternalId { get; set; }

    /// <summary>connected | disabled | error</summary>
    public string Status { get; set; } = "disabled";

    public string? SettingsJson { get; set; }

    public DateTimeOffset CreatedAt { get; set; } = DateTimeOffset.UtcNow;
}

/// <summary>External webhook event, deduplicated by provider event id.</summary>
public class WebhookEvent
{
    public Guid Id { get; set; } = Guid.NewGuid();

    /// <summary>whatsapp</summary>
    public string Provider { get; set; } = string.Empty;

    public string ExternalEventId { get; set; } = string.Empty;

    public string PayloadJson { get; set; } = "{}";

    /// <summary>queued | processed | ignored | failed</summary>
    public string Status { get; set; } = "queued";

    public int Attempts { get; set; }

    public DateTimeOffset ReceivedAt { get; set; } = DateTimeOffset.UtcNow;

    public DateTimeOffset? ProcessedAt { get; set; }
}

/// <summary>Transactional work queue processed by background services.</summary>
public class OutboxMessage
{
    public Guid Id { get; set; } = Guid.NewGuid();

    /// <summary>whatsapp.inbound | whatsapp.outbound</summary>
    public string Type { get; set; } = string.Empty;

    public string PayloadJson { get; set; } = "{}";

    /// <summary>pending | processing | done | failed</summary>
    public string Status { get; set; } = "pending";

    public int Attempts { get; set; }

    public DateTimeOffset AvailableAt { get; set; } = DateTimeOffset.UtcNow;

    public DateTimeOffset? LockedAt { get; set; }

    public string? LastError { get; set; }

    /// <summary>Provider message id once sent (WhatsApp wamid).</summary>
    public string? ExternalId { get; set; }

    /// <summary>Provider delivery status (sent, delivered, read, failed).</summary>
    public string? DeliveryStatus { get; set; }

    public DateTimeOffset CreatedAt { get; set; } = DateTimeOffset.UtcNow;

    public DateTimeOffset? ProcessedAt { get; set; }
}

/// <summary>Commercial follow-up task created by the admin assistant.</summary>
public class FollowUpTask
{
    public Guid Id { get; set; } = Guid.NewGuid();

    public Guid WorkspaceId { get; set; }

    public Guid? LeadId { get; set; }

    public string Title { get; set; } = string.Empty;

    public string? Notes { get; set; }

    /// <summary>open | done | cancelled</summary>
    public string Status { get; set; } = "open";

    public DateTimeOffset? DueAt { get; set; }

    public Guid? CreatedByUserId { get; set; }

    public DateTimeOffset CreatedAt { get; set; } = DateTimeOffset.UtcNow;

    public DateTimeOffset? CompletedAt { get; set; }
}
