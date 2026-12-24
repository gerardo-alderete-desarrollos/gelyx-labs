namespace GelyxLabs.Application.Features.GelyxAi;

using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using GelyxLabs.Application.Abstractions.Cqrs;
using GelyxLabs.Application.Abstractions.Messaging;
using GelyxLabs.Application.Features.Notifications;
using GelyxLabs.Domain.Common;
using GelyxLabs.Domain.Entities;

public static class OutboxTypes
{
    public const string WhatsAppInbound = "whatsapp.inbound";
    public const string WhatsAppOutbound = "whatsapp.outbound";
}

public sealed record WhatsAppInboundMessage(string ProviderMessageId, string From, string Text, DateTimeOffset ReceivedAt);

public sealed record WhatsAppStatusUpdate(string ProviderMessageId, string Status);

public sealed record WhatsAppWebhookData(IReadOnlyList<WhatsAppInboundMessage> Messages, IReadOnlyList<WhatsAppStatusUpdate> Statuses)
{
    public static readonly WhatsAppWebhookData Empty = new([], []);
}

public sealed record WhatsAppOutboundMessage(Guid WorkspaceId, Guid ConversationId, string To, string Text);

/// <summary>Validates Meta's X-Hub-Signature-256: sha256=HMAC-SHA256(app secret, raw body).</summary>
public static class WhatsAppSignature
{
    public static bool IsValid(string? appSecret, string? payload, string? signatureHeader)
    {
        if (string.IsNullOrWhiteSpace(appSecret) || string.IsNullOrEmpty(payload) || string.IsNullOrWhiteSpace(signatureHeader))
            return false;
        var expected = "sha256=" + Convert.ToHexString(
            HMACSHA256.HashData(Encoding.UTF8.GetBytes(appSecret), Encoding.UTF8.GetBytes(payload))).ToLowerInvariant();
        return CryptographicOperations.FixedTimeEquals(
            Encoding.UTF8.GetBytes(expected),
            Encoding.UTF8.GetBytes(signatureHeader.Trim().ToLowerInvariant()));
    }
}

/// <summary>Normalizes WhatsApp Cloud API webhook payloads (text messages and delivery statuses).</summary>
public static class WhatsAppWebhookParser
{
    public static WhatsAppWebhookData Parse(string payloadJson)
    {
        try
        {
            using var document = JsonDocument.Parse(payloadJson);
            var root = document.RootElement;
            if (!root.TryGetProperty("entry", out var entries) || entries.ValueKind != JsonValueKind.Array)
                return WhatsAppWebhookData.Empty;

            var messages = new List<WhatsAppInboundMessage>();
            var statuses = new List<WhatsAppStatusUpdate>();
            foreach (var entry in entries.EnumerateArray())
            {
                if (!entry.TryGetProperty("changes", out var changes) || changes.ValueKind != JsonValueKind.Array) continue;
                foreach (var change in changes.EnumerateArray())
                {
                    if (!change.TryGetProperty("value", out var value)) continue;
                    if (value.TryGetProperty("messages", out var rawMessages) && rawMessages.ValueKind == JsonValueKind.Array)
                    {
                        foreach (var message in rawMessages.EnumerateArray())
                        {
                            var id = message.TryGetProperty("id", out var idElement) ? idElement.GetString() : null;
                            var from = message.TryGetProperty("from", out var fromElement) ? fromElement.GetString() : null;
                            // Only text messages are handled in this phase; other types are ignored.
                            var text = message.TryGetProperty("type", out var type) && type.GetString() == "text" &&
                                       message.TryGetProperty("text", out var textElement) &&
                                       textElement.TryGetProperty("body", out var body)
                                ? body.GetString()
                                : null;
                            if (string.IsNullOrWhiteSpace(id) || string.IsNullOrWhiteSpace(from) || string.IsNullOrWhiteSpace(text))
                                continue;
                            var receivedAt = message.TryGetProperty("timestamp", out var timestamp) &&
                                             long.TryParse(timestamp.GetString(), out var seconds)
                                ? DateTimeOffset.FromUnixTimeSeconds(seconds)
                                : DateTimeOffset.UtcNow;
                            messages.Add(new WhatsAppInboundMessage(id, from, text, receivedAt));
                        }
                    }
                    if (value.TryGetProperty("statuses", out var rawStatuses) && rawStatuses.ValueKind == JsonValueKind.Array)
                    {
                        foreach (var status in rawStatuses.EnumerateArray())
                        {
                            var id = status.TryGetProperty("id", out var idElement) ? idElement.GetString() : null;
                            var state = status.TryGetProperty("status", out var stateElement) ? stateElement.GetString() : null;
                            if (!string.IsNullOrWhiteSpace(id) && !string.IsNullOrWhiteSpace(state))
                                statuses.Add(new WhatsAppStatusUpdate(id, state));
                        }
                    }
                }
            }
            return new WhatsAppWebhookData(messages, statuses);
        }
        catch (JsonException)
        {
            return WhatsAppWebhookData.Empty;
        }
    }
}

public sealed record ReceiveWhatsAppWebhookCommand(string PayloadJson) : ICommand<int>;

public sealed record ProcessWhatsAppInboundCommand(Guid OutboxId) : ICommand<bool>;

public sealed record SendWhatsAppOutboundCommand(Guid OutboxId) : ICommand<string?>;

public sealed record GetChannelsQuery : IQuery<IReadOnlyList<ChannelDto>>;

public sealed record ChannelDto(string Kind, string DisplayName, string Status, bool Configured, string? ExternalId);

/// <summary>Validates, deduplicates and queues webhook events. No AI runs inside the webhook request.</summary>
public sealed class ReceiveWhatsAppWebhookHandler(IGelyxAiRepository repository)
    : ICommandHandler<ReceiveWhatsAppWebhookCommand, int>
{
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);

    public async Task<Result<int>> Handle(ReceiveWhatsAppWebhookCommand command, CancellationToken cancellationToken)
    {
        var data = WhatsAppWebhookParser.Parse(command.PayloadJson);
        var queued = 0;

        foreach (var message in data.Messages)
        {
            if (await repository.WebhookEventExistsAsync("whatsapp", message.ProviderMessageId, cancellationToken)) continue;
            await repository.AddWebhookEventAsync(new WebhookEvent
            {
                Provider = "whatsapp",
                ExternalEventId = message.ProviderMessageId,
                PayloadJson = command.PayloadJson
            }, cancellationToken);
            await repository.AddOutboxMessageAsync(new OutboxMessage
            {
                Type = OutboxTypes.WhatsAppInbound,
                PayloadJson = JsonSerializer.Serialize(message, JsonOptions)
            }, cancellationToken);
            queued += 1;
        }

        foreach (var status in data.Statuses)
        {
            var eventId = $"{status.ProviderMessageId}:{status.Status}";
            if (await repository.WebhookEventExistsAsync("whatsapp", eventId, cancellationToken)) continue;
            await repository.AddWebhookEventAsync(new WebhookEvent
            {
                Provider = "whatsapp",
                ExternalEventId = eventId,
                PayloadJson = command.PayloadJson,
                Status = "processed",
                ProcessedAt = DateTimeOffset.UtcNow,
                Attempts = 1
            }, cancellationToken);
            await repository.UpdateOutboundDeliveryStatusAsync(status.ProviderMessageId, status.Status, cancellationToken);
            queued += 1;
        }

        await repository.SaveChangesAsync(cancellationToken);
        return Result.Success(queued);
    }
}

/// <summary>Turns one inbound WhatsApp message into a conversation turn and queues the reply.</summary>
public sealed class ProcessWhatsAppInboundHandler(
    IGelyxAiRepository repository,
    IWorkspaceContext workspace,
    IAgentOrchestrator orchestrator) : ICommandHandler<ProcessWhatsAppInboundCommand, bool>
{
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);

    public async Task<Result<bool>> Handle(ProcessWhatsAppInboundCommand command, CancellationToken cancellationToken)
    {
        var outbox = await repository.FindOutboxMessageAsync(command.OutboxId, cancellationToken);
        if (outbox is null || outbox.Status != "processing") return Result.Success(false);
        WhatsAppInboundMessage? inbound;
        try
        {
            inbound = JsonSerializer.Deserialize<WhatsAppInboundMessage>(outbox.PayloadJson, JsonOptions);
        }
        catch (JsonException)
        {
            inbound = null;
        }
        if (inbound is null) return Result.Failure<bool>(GelyxAiError.InvalidArguments);

        var workspaceId = await workspace.GetWorkspaceIdAsync(cancellationToken);
        var agent = await repository.FindAgentAsync(workspaceId, GelyxAiAgentKeys.Commercial, cancellationToken);
        if (agent is null) return Result.Failure<bool>(GelyxAiError.AgentNotFound);

        var conversation = await repository.FindConversationByContactAsync("whatsapp", inbound.From, cancellationToken);
        if (conversation is null || conversation.WorkspaceId != workspaceId)
        {
            conversation = new Conversation
            {
                WorkspaceId = workspaceId,
                AgentConfigId = agent.Id,
                Channel = "whatsapp",
                ExternalContactId = inbound.From,
                Status = "active"
            };
            await repository.AddConversationAsync(conversation, cancellationToken);
            await repository.SaveChangesAsync(cancellationToken);
        }
        conversation.LastInboundAt = inbound.ReceivedAt;
        await repository.AddMessageAsync(new Message
        {
            ConversationId = conversation.Id,
            Role = "user",
            Content = inbound.Text,
            ProviderMessageId = inbound.ProviderMessageId
        }, cancellationToken);
        await repository.SaveChangesAsync(cancellationToken);
        await repository.MarkWebhookEventAsync("whatsapp", inbound.ProviderMessageId, "processed", cancellationToken);

        var reply = await orchestrator.RunAsync(
            new AgentRunRequest(workspaceId, GelyxAiAgentKeys.Commercial, conversation.Id, inbound.Text, null),
            cancellationToken);
        if (reply.IsFailure) return Result.Failure<bool>(reply.Error);

        // The reply is delivered through the outbox too (retries, delivery statuses).
        await repository.AddOutboxMessageAsync(new OutboxMessage
        {
            Type = OutboxTypes.WhatsAppOutbound,
            PayloadJson = JsonSerializer.Serialize(new WhatsAppOutboundMessage(workspaceId, conversation.Id, inbound.From, reply.Value.Reply), JsonOptions)
        }, cancellationToken);
        await repository.SaveChangesAsync(cancellationToken);
        return Result.Success(true);
    }
}

/// <summary>Sends a queued reply respecting the 24h customer service window.</summary>
public sealed class SendWhatsAppOutboundHandler(IGelyxAiRepository repository, IWhatsAppSender sender)
    : ICommandHandler<SendWhatsAppOutboundCommand, string?>
{
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);

    public async Task<Result<string?>> Handle(SendWhatsAppOutboundCommand command, CancellationToken cancellationToken)
    {
        var outbox = await repository.FindOutboxMessageAsync(command.OutboxId, cancellationToken);
        if (outbox is null || outbox.Status != "processing") return Result.Success<string?>(null);
        WhatsAppOutboundMessage? payload;
        try
        {
            payload = JsonSerializer.Deserialize<WhatsAppOutboundMessage>(outbox.PayloadJson, JsonOptions);
        }
        catch (JsonException)
        {
            payload = null;
        }
        if (payload is null) return Result.Failure<string?>(GelyxAiError.InvalidArguments);

        var conversation = await repository.FindConversationAsync(payload.ConversationId, payload.WorkspaceId, cancellationToken);
        // Outside the 24h window only approved templates are allowed; this phase sends none.
        if (conversation?.LastInboundAt is { } lastInbound && DateTimeOffset.UtcNow - lastInbound > TimeSpan.FromHours(24))
            return Result.Failure<string?>(GelyxAiError.WhatsAppWindowClosed);

        // WhatsApp does not render markdown; strip it before sending.
        var providerMessageId = await sender.SendTextAsync(payload.To, WhatsAppText.ToPlainText(payload.Text), cancellationToken);
        return Result.Success(providerMessageId);
    }
}

public sealed class GetChannelsHandler(IGelyxAiRepository repository, IWorkspaceContext workspace, IWhatsAppSender sender)
    : IQueryHandler<GetChannelsQuery, IReadOnlyList<ChannelDto>>
{
    public async Task<Result<IReadOnlyList<ChannelDto>>> Handle(GetChannelsQuery query, CancellationToken cancellationToken)
    {
        var workspaceId = await workspace.GetWorkspaceIdAsync(cancellationToken);
        var channels = await repository.GetChannelsAsync(workspaceId, cancellationToken);
        return Result.Success<IReadOnlyList<ChannelDto>>(channels
            .Select(channel => new ChannelDto(
                channel.Kind,
                channel.DisplayName,
                channel.Status,
                Configured: channel.Kind == "whatsapp" ? sender.IsConfigured : true,
                channel.ExternalId))
            .ToArray());
    }
}
