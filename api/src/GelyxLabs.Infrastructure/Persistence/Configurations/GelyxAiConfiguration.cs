namespace GelyxLabs.Infrastructure.Persistence.Configurations;

using GelyxLabs.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

public sealed class WorkspaceConfiguration : IEntityTypeConfiguration<Workspace>
{
    public void Configure(EntityTypeBuilder<Workspace> builder)
    {
        builder.ToTable("workspaces");
        builder.HasKey(workspace => workspace.Id);
        builder.Property(workspace => workspace.Slug).HasMaxLength(100).IsRequired();
        builder.Property(workspace => workspace.Name).HasMaxLength(200).IsRequired();
        builder.HasIndex(workspace => workspace.Slug).IsUnique();
    }
}

public sealed class AgentConfigConfiguration : IEntityTypeConfiguration<AgentConfig>
{
    public void Configure(EntityTypeBuilder<AgentConfig> builder)
    {
        builder.ToTable("agent_configs");
        builder.HasKey(agent => agent.Id);
        builder.Property(agent => agent.Key).HasMaxLength(50).IsRequired();
        builder.Property(agent => agent.Name).HasMaxLength(200).IsRequired();
        builder.Property(agent => agent.SystemPrompt).IsRequired();
        builder.Property(agent => agent.Model).HasMaxLength(100);
        builder.Property(agent => agent.Temperature).HasPrecision(3, 2);
        builder.HasIndex(agent => new { agent.WorkspaceId, agent.Key }).IsUnique();
        builder.HasOne<Workspace>().WithMany().HasForeignKey(agent => agent.WorkspaceId).OnDelete(DeleteBehavior.Cascade);
    }
}

public sealed class AgentVersionConfiguration : IEntityTypeConfiguration<AgentVersion>
{
    public void Configure(EntityTypeBuilder<AgentVersion> builder)
    {
        builder.ToTable("agent_versions");
        builder.HasKey(version => version.Id);
        builder.Property(version => version.SystemPrompt).IsRequired();
        builder.HasIndex(version => new { version.AgentConfigId, version.Version }).IsUnique();
        builder.HasOne<AgentConfig>().WithMany().HasForeignKey(version => version.AgentConfigId).OnDelete(DeleteBehavior.Cascade);
    }
}

public sealed class AgentToolConfiguration : IEntityTypeConfiguration<AgentTool>
{
    public void Configure(EntityTypeBuilder<AgentTool> builder)
    {
        builder.ToTable("agent_tools");
        builder.HasKey(tool => tool.Id);
        builder.Property(tool => tool.ToolKey).HasMaxLength(100).IsRequired();
        builder.HasIndex(tool => new { tool.AgentConfigId, tool.ToolKey }).IsUnique();
        builder.HasOne<AgentConfig>().WithMany().HasForeignKey(tool => tool.AgentConfigId).OnDelete(DeleteBehavior.Cascade);
    }
}

public sealed class ConversationConfiguration : IEntityTypeConfiguration<Conversation>
{
    public void Configure(EntityTypeBuilder<Conversation> builder)
    {
        builder.ToTable("ai_conversations");
        builder.HasKey(conversation => conversation.Id);
        builder.Property(conversation => conversation.Channel).HasMaxLength(20).IsRequired();
        builder.Property(conversation => conversation.Status).HasMaxLength(20).IsRequired();
        builder.Property(conversation => conversation.ExternalContactId).HasMaxLength(200);
        builder.Property(conversation => conversation.PublicToken).HasMaxLength(100);
        builder.HasIndex(conversation => conversation.PublicToken).IsUnique().HasFilter("public_token IS NOT NULL");
        builder.Property(conversation => conversation.Summary).HasMaxLength(4000);
        builder.HasIndex(conversation => new { conversation.WorkspaceId, conversation.LastMessageAt });
        builder.HasIndex(conversation => conversation.LeadId);
        builder.HasIndex(conversation => conversation.ExternalContactId);
        builder.HasOne<Workspace>().WithMany().HasForeignKey(conversation => conversation.WorkspaceId).OnDelete(DeleteBehavior.Cascade);
        builder.HasOne<AgentConfig>().WithMany().HasForeignKey(conversation => conversation.AgentConfigId).OnDelete(DeleteBehavior.Restrict);
    }
}

public sealed class MessageConfiguration : IEntityTypeConfiguration<Message>
{
    public void Configure(EntityTypeBuilder<Message> builder)
    {
        builder.ToTable("ai_messages");
        builder.HasKey(message => message.Id);
        builder.Property(message => message.Role).HasMaxLength(20).IsRequired();
        builder.Property(message => message.Content).IsRequired();
        builder.Property(message => message.ToolName).HasMaxLength(100);
        builder.Property(message => message.ProviderMessageId).HasMaxLength(200);
        builder.HasIndex(message => new { message.ConversationId, message.CreatedAt });
        builder.HasIndex(message => message.ProviderMessageId).IsUnique().HasFilter("provider_message_id IS NOT NULL");
        builder.HasOne<Conversation>().WithMany().HasForeignKey(message => message.ConversationId).OnDelete(DeleteBehavior.Cascade);
    }
}

public sealed class AiUsageRecordConfiguration : IEntityTypeConfiguration<AiUsageRecord>
{
    public void Configure(EntityTypeBuilder<AiUsageRecord> builder)
    {
        builder.ToTable("ai_usage_records");
        builder.HasKey(usage => usage.Id);
        builder.Property(usage => usage.Provider).HasMaxLength(50).IsRequired();
        builder.Property(usage => usage.Model).HasMaxLength(100).IsRequired();
        builder.Property(usage => usage.EstimatedCostUsd).HasPrecision(12, 6);
        builder.HasIndex(usage => new { usage.WorkspaceId, usage.CreatedAt });
    }
}

public sealed class ToolExecutionConfiguration : IEntityTypeConfiguration<ToolExecution>
{
    public void Configure(EntityTypeBuilder<ToolExecution> builder)
    {
        builder.ToTable("ai_tool_executions");
        builder.HasKey(execution => execution.Id);
        builder.Property(execution => execution.ToolKey).HasMaxLength(100).IsRequired();
        builder.Property(execution => execution.Status).HasMaxLength(20).IsRequired();
        builder.Property(execution => execution.ErrorCode).HasMaxLength(100);
        builder.HasIndex(execution => new { execution.ConversationId, execution.CreatedAt });
    }
}

public sealed class KnowledgeDocumentConfiguration : IEntityTypeConfiguration<KnowledgeDocument>
{
    public void Configure(EntityTypeBuilder<KnowledgeDocument> builder)
    {
        builder.ToTable("ai_knowledge_documents");
        builder.HasKey(document => document.Id);
        builder.Property(document => document.Title).HasMaxLength(300).IsRequired();
        builder.Property(document => document.Source).HasMaxLength(20).IsRequired();
        builder.Property(document => document.Status).HasMaxLength(20).IsRequired();
        builder.Property(document => document.MimeType).HasMaxLength(100);
        builder.HasIndex(document => new { document.WorkspaceId, document.Status });
        builder.HasOne<Workspace>().WithMany().HasForeignKey(document => document.WorkspaceId).OnDelete(DeleteBehavior.Cascade);
    }
}

public sealed class KnowledgeChunkConfiguration : IEntityTypeConfiguration<KnowledgeChunk>
{
    public void Configure(EntityTypeBuilder<KnowledgeChunk> builder)
    {
        builder.ToTable("ai_knowledge_chunks");
        builder.HasKey(chunk => chunk.Id);
        builder.Property(chunk => chunk.Content).IsRequired();
        builder.HasIndex(chunk => new { chunk.KnowledgeDocumentId, chunk.ChunkIndex }).IsUnique();
        builder.HasOne<KnowledgeDocument>().WithMany().HasForeignKey(chunk => chunk.KnowledgeDocumentId).OnDelete(DeleteBehavior.Cascade);
    }
}

public sealed class ChannelConnectionConfiguration : IEntityTypeConfiguration<ChannelConnection>
{
    public void Configure(EntityTypeBuilder<ChannelConnection> builder)
    {
        builder.ToTable("channel_connections");
        builder.HasKey(connection => connection.Id);
        builder.Property(connection => connection.Kind).HasMaxLength(20).IsRequired();
        builder.Property(connection => connection.DisplayName).HasMaxLength(200).IsRequired();
        builder.Property(connection => connection.ExternalId).HasMaxLength(200);
        builder.Property(connection => connection.Status).HasMaxLength(20).IsRequired();
        builder.HasIndex(connection => new { connection.WorkspaceId, connection.Kind }).IsUnique();
        builder.HasOne<Workspace>().WithMany().HasForeignKey(connection => connection.WorkspaceId).OnDelete(DeleteBehavior.Cascade);
    }
}

public sealed class WebhookEventConfiguration : IEntityTypeConfiguration<WebhookEvent>
{
    public void Configure(EntityTypeBuilder<WebhookEvent> builder)
    {
        builder.ToTable("webhook_events");
        builder.HasKey(webhookEvent => webhookEvent.Id);
        builder.Property(webhookEvent => webhookEvent.Provider).HasMaxLength(30).IsRequired();
        builder.Property(webhookEvent => webhookEvent.ExternalEventId).HasMaxLength(200).IsRequired();
        builder.Property(webhookEvent => webhookEvent.Status).HasMaxLength(20).IsRequired();
        builder.HasIndex(webhookEvent => new { webhookEvent.Provider, webhookEvent.ExternalEventId }).IsUnique();
        builder.HasIndex(webhookEvent => webhookEvent.Status);
    }
}

public sealed class OutboxMessageConfiguration : IEntityTypeConfiguration<OutboxMessage>
{
    public void Configure(EntityTypeBuilder<OutboxMessage> builder)
    {
        builder.ToTable("outbox_messages");
        builder.HasKey(message => message.Id);
        builder.Property(message => message.Type).HasMaxLength(50).IsRequired();
        builder.Property(message => message.Status).HasMaxLength(20).IsRequired();
        builder.Property(message => message.LastError).HasMaxLength(1000);
        builder.Property(message => message.ExternalId).HasMaxLength(200);
        builder.Property(message => message.DeliveryStatus).HasMaxLength(30);
        builder.HasIndex(message => new { message.Status, message.AvailableAt });
        builder.HasIndex(message => message.ExternalId);
    }
}

public sealed class FollowUpTaskConfiguration : IEntityTypeConfiguration<FollowUpTask>
{
    public void Configure(EntityTypeBuilder<FollowUpTask> builder)
    {
        builder.ToTable("follow_up_tasks");
        builder.HasKey(task => task.Id);
        builder.Property(task => task.Title).HasMaxLength(300).IsRequired();
        builder.Property(task => task.Notes).HasMaxLength(2000);
        builder.Property(task => task.Status).HasMaxLength(20).IsRequired();
        builder.HasIndex(task => new { task.WorkspaceId, task.Status });
        builder.HasIndex(task => task.LeadId);
        builder.HasOne<Workspace>().WithMany().HasForeignKey(task => task.WorkspaceId).OnDelete(DeleteBehavior.Cascade);
    }
}
