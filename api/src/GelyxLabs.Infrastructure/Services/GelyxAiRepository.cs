namespace GelyxLabs.Infrastructure.Services;

using GelyxLabs.Application.Features.GelyxAi;
using GelyxLabs.Domain.Entities;
using GelyxLabs.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

public sealed class GelyxAiRepository(AppDbContext context) : IGelyxAiRepository
{
    public Task<AgentConfig?> FindAgentAsync(Guid workspaceId, string key, CancellationToken cancellationToken) =>
        context.AgentConfigs.SingleOrDefaultAsync(agent => agent.WorkspaceId == workspaceId && agent.Key == key, cancellationToken);

    public async Task<IReadOnlyList<AgentConfig>> GetAgentsAsync(Guid workspaceId, CancellationToken cancellationToken) =>
        await context.AgentConfigs.AsNoTracking()
            .Where(agent => agent.WorkspaceId == workspaceId)
            .OrderBy(agent => agent.Key)
            .ToListAsync(cancellationToken);

    public async Task<IReadOnlyList<string>> GetEnabledToolKeysAsync(Guid agentConfigId, CancellationToken cancellationToken) =>
        await context.AgentTools.AsNoTracking()
            .Where(tool => tool.AgentConfigId == agentConfigId && tool.IsEnabled)
            .OrderBy(tool => tool.ToolKey)
            .Select(tool => tool.ToolKey)
            .ToListAsync(cancellationToken);

    public async Task<IReadOnlySet<string>> GetConfirmationRequiredToolsAsync(Guid agentConfigId, CancellationToken cancellationToken) =>
        (await context.AgentTools.AsNoTracking()
            .Where(tool => tool.AgentConfigId == agentConfigId && tool.IsEnabled && tool.RequiresConfirmation)
            .Select(tool => tool.ToolKey)
            .ToListAsync(cancellationToken))
        .ToHashSet(StringComparer.Ordinal);

    public async Task<IReadOnlyDictionary<string, int>> GetToolLimitsAsync(Guid agentConfigId, CancellationToken cancellationToken) =>
        await context.AgentTools.AsNoTracking()
            .Where(tool => tool.AgentConfigId == agentConfigId && tool.IsEnabled)
            .ToDictionaryAsync(tool => tool.ToolKey, tool => tool.MaxCallsPerConversation, cancellationToken);

    public Task<int> CountToolExecutionsAsync(Guid conversationId, string toolKey, CancellationToken cancellationToken) =>
        context.AiToolExecutions.CountAsync(execution =>
            execution.ConversationId == conversationId && execution.ToolKey == toolKey && execution.Status == "success", cancellationToken);

    public async Task<int> NextAgentVersionAsync(Guid agentConfigId, CancellationToken cancellationToken)
    {
        var latest = await context.AgentVersions
            .Where(version => version.AgentConfigId == agentConfigId)
            .Select(version => (int?)version.Version)
            .MaxAsync(cancellationToken);
        return (latest ?? 0) + 1;
    }

    public async Task AddAgentVersionAsync(AgentVersion version, CancellationToken cancellationToken) =>
        await context.AgentVersions.AddAsync(version, cancellationToken);

    public async Task ReplaceAgentToolsAsync(Guid agentConfigId, IReadOnlyList<string> toolKeys, CancellationToken cancellationToken)
    {
        var existing = await context.AgentTools.Where(tool => tool.AgentConfigId == agentConfigId).ToListAsync(cancellationToken);
        context.AgentTools.RemoveRange(existing);
        var distinct = toolKeys.Where(key => !string.IsNullOrWhiteSpace(key)).Select(key => key.Trim()).Distinct(StringComparer.Ordinal);
        foreach (var key in distinct)
        {
            await context.AgentTools.AddAsync(new AgentTool { AgentConfigId = agentConfigId, ToolKey = key, IsEnabled = true }, cancellationToken);
        }
    }

    public Task<Conversation?> FindConversationAsync(Guid id, Guid workspaceId, CancellationToken cancellationToken) =>
        context.AiConversations.SingleOrDefaultAsync(conversation => conversation.Id == id && conversation.WorkspaceId == workspaceId, cancellationToken);

    public Task<Conversation?> FindConversationByPublicTokenAsync(string token, CancellationToken cancellationToken) =>
        context.AiConversations.SingleOrDefaultAsync(conversation => conversation.PublicToken == token, cancellationToken);

    public async Task AddConversationAsync(Conversation conversation, CancellationToken cancellationToken) =>
        await context.AiConversations.AddAsync(conversation, cancellationToken);

    public async Task<IReadOnlyList<Message>> GetMessagesAsync(Guid conversationId, int take, CancellationToken cancellationToken) =>
        await context.AiMessages.AsNoTracking()
            .Where(message => message.ConversationId == conversationId)
            .OrderByDescending(message => message.CreatedAt)
            .Take(take)
            .OrderBy(message => message.CreatedAt)
            .ToListAsync(cancellationToken);

    public async Task AddMessageAsync(Message message, CancellationToken cancellationToken) =>
        await context.AiMessages.AddAsync(message, cancellationToken);

    public async Task AddUsageAsync(AiUsageRecord usage, CancellationToken cancellationToken) =>
        await context.AiUsageRecords.AddAsync(usage, cancellationToken);

    public async Task AddToolExecutionAsync(ToolExecution execution, CancellationToken cancellationToken) =>
        await context.AiToolExecutions.AddAsync(execution, cancellationToken);

    public Task<ToolExecution?> FindToolExecutionAsync(Guid id, CancellationToken cancellationToken) =>
        context.AiToolExecutions.SingleOrDefaultAsync(execution => execution.Id == id, cancellationToken);

    public async Task<GelyxLabs.Application.PagedResult<Conversation>> GetConversationsAsync(Guid workspaceId, int page, int pageSize, CancellationToken cancellationToken)
    {
        var query = context.AiConversations.AsNoTracking().Where(conversation => conversation.WorkspaceId == workspaceId);
        var total = await query.CountAsync(cancellationToken);
        var items = await query
            .OrderByDescending(conversation => conversation.LastMessageAt)
            .Skip((page - 1) * pageSize)
            .Take(pageSize)
            .ToListAsync(cancellationToken);
        return new GelyxLabs.Application.PagedResult<Conversation>(items, total, page, pageSize);
    }

    public Task<string?> FindLeadNameAsync(Guid leadId, CancellationToken cancellationToken) =>
        context.Leads.Where(lead => lead.Id == leadId).Select(lead => lead.Name).SingleOrDefaultAsync(cancellationToken);

    public Task<string?> FindAgentKeyAsync(Guid agentConfigId, CancellationToken cancellationToken) =>
        context.AgentConfigs.Where(agent => agent.Id == agentConfigId).Select(agent => agent.Key).SingleOrDefaultAsync(cancellationToken);

    public async Task<IReadOnlyList<KnowledgeDocument>> GetKnowledgeAsync(Guid workspaceId, CancellationToken cancellationToken) =>
        await context.AiKnowledgeDocuments.AsNoTracking()
            .Where(document => document.WorkspaceId == workspaceId)
            .OrderByDescending(document => document.UpdatedAt)
            .ToListAsync(cancellationToken);

    public Task<KnowledgeDocument?> FindKnowledgeAsync(Guid id, Guid workspaceId, CancellationToken cancellationToken) =>
        context.AiKnowledgeDocuments.SingleOrDefaultAsync(document => document.Id == id && document.WorkspaceId == workspaceId, cancellationToken);

    public async Task AddKnowledgeAsync(KnowledgeDocument document, IReadOnlyList<KnowledgeChunk> chunks, CancellationToken cancellationToken)
    {
        await context.AiKnowledgeDocuments.AddAsync(document, cancellationToken);
        await context.AiKnowledgeChunks.AddRangeAsync(chunks, cancellationToken);
    }

    public Task<int> CountChunksAsync(Guid documentId, CancellationToken cancellationToken) =>
        context.AiKnowledgeChunks.CountAsync(chunk => chunk.KnowledgeDocumentId == documentId, cancellationToken);

    public Task<bool> WebhookEventExistsAsync(string provider, string externalEventId, CancellationToken cancellationToken) =>
        context.WebhookEvents.AnyAsync(webhookEvent => webhookEvent.Provider == provider && webhookEvent.ExternalEventId == externalEventId, cancellationToken);

    public async Task AddWebhookEventAsync(WebhookEvent webhookEvent, CancellationToken cancellationToken) =>
        await context.WebhookEvents.AddAsync(webhookEvent, cancellationToken);

    public async Task MarkWebhookEventAsync(string provider, string externalEventId, string status, CancellationToken cancellationToken)
    {
        var webhookEvent = await context.WebhookEvents
            .SingleOrDefaultAsync(item => item.Provider == provider && item.ExternalEventId == externalEventId, cancellationToken);
        if (webhookEvent is null) return;
        webhookEvent.Status = status;
        webhookEvent.ProcessedAt = DateTimeOffset.UtcNow;
        webhookEvent.Attempts += 1;
    }

    public async Task AddOutboxMessageAsync(OutboxMessage message, CancellationToken cancellationToken) =>
        await context.OutboxMessages.AddAsync(message, cancellationToken);

    public Task<OutboxMessage?> FindOutboxMessageAsync(Guid id, CancellationToken cancellationToken) =>
        context.OutboxMessages.SingleOrDefaultAsync(message => message.Id == id, cancellationToken);

    public async Task<IReadOnlyList<OutboxMessage>> ClaimOutboxAsync(int take, CancellationToken cancellationToken)
    {
        // The Npgsql retry strategy requires running user transactions inside an execution strategy.
        var strategy = context.Database.CreateExecutionStrategy();
        return await strategy.ExecuteAsync(async () =>
        {
            await using var transaction = await context.Database.BeginTransactionAsync(cancellationToken);
            // SKIP LOCKED keeps concurrent workers from claiming the same rows.
            var ids = await context.Database.SqlQuery<Guid>($"""
                SELECT id AS "Value" FROM outbox_messages
                WHERE status = 'pending' AND available_at <= now()
                ORDER BY created_at
                LIMIT {take}
                FOR UPDATE SKIP LOCKED
                """).ToListAsync(cancellationToken);
            if (ids.Count == 0)
            {
                await transaction.CommitAsync(cancellationToken);
                return (IReadOnlyList<OutboxMessage>)[];
            }
            var messages = await context.OutboxMessages.Where(message => ids.Contains(message.Id)).ToListAsync(cancellationToken);
            foreach (var message in messages)
            {
                message.Status = "processing";
                message.LockedAt = DateTimeOffset.UtcNow;
                message.Attempts += 1;
            }
            await context.SaveChangesAsync(cancellationToken);
            await transaction.CommitAsync(cancellationToken);
            return messages;
        });
    }

    public async Task SaveOutboxResultAsync(Guid id, string status, string? error, string? externalId, DateTimeOffset? availableAt, CancellationToken cancellationToken)
    {
        var message = await context.OutboxMessages.SingleOrDefaultAsync(item => item.Id == id, cancellationToken);
        if (message is null) return;
        message.Status = status;
        message.LastError = error;
        if (externalId is not null) message.ExternalId = externalId;
        if (availableAt is { } nextAttempt) message.AvailableAt = nextAttempt;
        if (status is "done" or "failed") message.ProcessedAt = DateTimeOffset.UtcNow;
        await context.SaveChangesAsync(cancellationToken);
    }

    public async Task UpdateOutboundDeliveryStatusAsync(string externalId, string status, CancellationToken cancellationToken)
    {
        var message = await context.OutboxMessages.FirstOrDefaultAsync(item => item.ExternalId == externalId, cancellationToken);
        if (message is null) return;
        message.DeliveryStatus = status;
    }

    public Task<Conversation?> FindConversationByContactAsync(string channel, string externalContactId, CancellationToken cancellationToken) =>
        context.AiConversations
            .Where(conversation => conversation.Channel == channel && conversation.ExternalContactId == externalContactId)
            .OrderByDescending(conversation => conversation.LastMessageAt)
            .FirstOrDefaultAsync(cancellationToken);

    public async Task<IReadOnlyList<ChannelConnection>> GetChannelsAsync(Guid workspaceId, CancellationToken cancellationToken) =>
        await context.ChannelConnections.AsNoTracking()
            .Where(connection => connection.WorkspaceId == workspaceId)
            .OrderBy(connection => connection.Kind)
            .ToListAsync(cancellationToken);

    public async Task<IReadOnlyList<FollowUpTask>> GetFollowUpTasksAsync(Guid workspaceId, string? status, CancellationToken cancellationToken)
    {
        var query = context.FollowUpTasks.AsNoTracking().Where(task => task.WorkspaceId == workspaceId);
        if (!string.IsNullOrWhiteSpace(status)) query = query.Where(task => task.Status == status);
        return await query.OrderBy(task => task.DueAt ?? DateTimeOffset.MaxValue).ThenByDescending(task => task.CreatedAt).ToListAsync(cancellationToken);
    }

    public async Task AddFollowUpTaskAsync(FollowUpTask task, CancellationToken cancellationToken) =>
        await context.FollowUpTasks.AddAsync(task, cancellationToken);

    public Task<Conversation?> FindLatestConversationByLeadAsync(Guid workspaceId, Guid leadId, CancellationToken cancellationToken) =>
        context.AiConversations
            .Where(conversation => conversation.WorkspaceId == workspaceId && conversation.LeadId == leadId)
            .OrderByDescending(conversation => conversation.LastMessageAt)
            .FirstOrDefaultAsync(cancellationToken);

    public async Task<AiMetricsDto> GetAiMetricsAsync(Guid workspaceId, DateTimeOffset since, CancellationToken cancellationToken)
    {
        var usage = await context.AiUsageRecords.AsNoTracking()
            .Where(record => record.WorkspaceId == workspaceId && record.CreatedAt >= since)
            .GroupBy(record => record.CreatedAt.Date)
            .Select(group => new AiUsageDayDto(
                group.Key.ToString("yyyy-MM-dd"),
                group.Count(),
                group.Sum(record => record.InputTokens),
                group.Sum(record => record.OutputTokens)))
            .ToListAsync(cancellationToken);
        var inputTokens = usage.Sum(day => day.InputTokens);
        var outputTokens = usage.Sum(day => day.OutputTokens);
        return new AiMetricsDto(
            await context.AiConversations.AsNoTracking().CountAsync(conversation => conversation.WorkspaceId == workspaceId && conversation.LastMessageAt >= since, cancellationToken),
            await context.AiMessages.AsNoTracking().CountAsync(message => message.CreatedAt >= since &&
                context.AiConversations.Any(conversation => conversation.Id == message.ConversationId && conversation.WorkspaceId == workspaceId), cancellationToken),
            await context.AiToolExecutions.AsNoTracking().CountAsync(execution => execution.CreatedAt >= since &&
                context.AiConversations.Any(conversation => conversation.Id == execution.ConversationId && conversation.WorkspaceId == workspaceId), cancellationToken),
            inputTokens,
            outputTokens,
            await context.AiUsageRecords.AsNoTracking()
                .Where(record => record.WorkspaceId == workspaceId && record.CreatedAt >= since)
                .SumAsync(record => record.EstimatedCostUsd, cancellationToken),
            usage.OrderBy(day => day.Date).ToArray());
    }

    public Task<FollowUpTask?> FindFollowUpTaskAsync(Guid id, CancellationToken cancellationToken) =>
        context.FollowUpTasks.SingleOrDefaultAsync(task => task.Id == id, cancellationToken);

    /// <summary>Retention: archives old conversations and blanks their messages (12 months by default).</summary>
    public async Task<int> PurgeExpiredConversationsAsync(DateTimeOffset before, CancellationToken cancellationToken)
    {
        var ids = await context.AiConversations
            .Where(conversation => !conversation.IsArchived && conversation.LastMessageAt < before)
            .Select(conversation => conversation.Id)
            .ToListAsync(cancellationToken);
        if (ids.Count == 0) return 0;
        const string RedactedContent = "[retirado por política de retención]";
        await context.AiMessages
            .Where(message => ids.Contains(message.ConversationId))
            .ExecuteUpdateAsync(setters => setters
                .SetProperty(message => message.Content, RedactedContent)
                .SetProperty(message => message.ToolPayloadJson, (string?)null), cancellationToken);
        await context.AiConversations
            .Where(conversation => ids.Contains(conversation.Id))
            .ExecuteUpdateAsync(setters => setters
                .SetProperty(conversation => conversation.IsArchived, true)
                .SetProperty(conversation => conversation.Status, "closed")
                .SetProperty(conversation => conversation.Summary, (string?)null)
                .SetProperty(conversation => conversation.ExternalContactId, (string?)null), cancellationToken);
        return ids.Count;
    }

    public Task SaveChangesAsync(CancellationToken cancellationToken) => context.SaveChangesAsync(cancellationToken);
}
