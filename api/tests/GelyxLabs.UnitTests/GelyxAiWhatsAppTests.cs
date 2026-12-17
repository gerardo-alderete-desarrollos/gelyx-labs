using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using GelyxLabs.Application.Abstractions.Messaging;
using GelyxLabs.Application.Features.GelyxAi;
using GelyxLabs.Domain.Common;
using GelyxLabs.Domain.Entities;
using NSubstitute;
using Xunit;

namespace GelyxLabs.UnitTests;

public sealed class GelyxAiWhatsAppTests
{
    private const string TextPayload = """
        {
          "object": "whatsapp_business_account",
          "entry": [{
            "id": "waba-id",
            "changes": [{
              "field": "messages",
              "value": {
                "messaging_product": "whatsapp",
                "metadata": { "phone_number_id": "123" },
                "messages": [
                  { "from": "5215512345678", "id": "wamid.IN1", "timestamp": "1766000000", "type": "text", "text": { "body": "Hola, quiero una tienda" } },
                  { "from": "5215512345678", "id": "wamid.IN2", "timestamp": "1766000001", "type": "image", "image": { "id": "media" } }
                ],
                "statuses": [
                  { "id": "wamid.OUT1", "status": "delivered", "recipient_id": "5215512345678" }
                ]
              }
            }]
          }]
        }
        """;

    [Fact]
    public void Parser_NormalizesTextMessagesAndStatuses()
    {
        var data = WhatsAppWebhookParser.Parse(TextPayload);

        var message = Assert.Single(data.Messages);
        Assert.Equal("wamid.IN1", message.ProviderMessageId);
        Assert.Equal("5215512345678", message.From);
        Assert.Equal("Hola, quiero una tienda", message.Text);
        var status = Assert.Single(data.Statuses);
        Assert.Equal("wamid.OUT1:delivered", $"{status.ProviderMessageId}:{status.Status}");
    }

    [Fact]
    public void Parser_ReturnsEmptyForInvalidPayloads()
    {
        Assert.Empty(WhatsAppWebhookParser.Parse("not json").Messages);
        Assert.Empty(WhatsAppWebhookParser.Parse("{}").Messages);
    }

    [Fact]
    public void Signature_ValidatesTheMetaHmac()
    {
        const string secret = "test-secret";
        const string payload = """{"hello":"world"}""";
        var valid = "sha256=" + Convert.ToHexString(HMACSHA256.HashData(Encoding.UTF8.GetBytes(secret), Encoding.UTF8.GetBytes(payload))).ToLowerInvariant();

        Assert.True(WhatsAppSignature.IsValid(secret, payload, valid));
        Assert.False(WhatsAppSignature.IsValid(secret, payload, valid[..^2] + "00"));
        Assert.False(WhatsAppSignature.IsValid(secret, payload, null));
        Assert.False(WhatsAppSignature.IsValid(null, payload, valid));
    }

    [Fact]
    public async Task ReceiveWebhook_DeduplicatesAndQueuesMessages()
    {
        var repository = Substitute.For<IGelyxAiRepository>();
        repository.WebhookEventExistsAsync("whatsapp", "wamid.IN1", Arg.Any<CancellationToken>()).Returns(true);
        repository.WebhookEventExistsAsync("whatsapp", "wamid.OUT1:delivered", Arg.Any<CancellationToken>()).Returns(false);

        var result = await new ReceiveWhatsAppWebhookHandler(repository)
            .Handle(new ReceiveWhatsAppWebhookCommand(TextPayload), CancellationToken.None);

        Assert.True(result.IsSuccess);
        Assert.Equal(1, result.Value); // only the status update is new
        await repository.DidNotReceive().AddOutboxMessageAsync(Arg.Any<OutboxMessage>(), Arg.Any<CancellationToken>());
        await repository.Received(1).UpdateOutboundDeliveryStatusAsync("wamid.OUT1", "delivered", Arg.Any<CancellationToken>());
        await repository.Received(1).SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task ReceiveWebhook_QueuesNewMessagesInTheOutbox()
    {
        var repository = Substitute.For<IGelyxAiRepository>();
        repository.WebhookEventExistsAsync(Arg.Any<string>(), Arg.Any<string>(), Arg.Any<CancellationToken>()).Returns(false);

        var result = await new ReceiveWhatsAppWebhookHandler(repository)
            .Handle(new ReceiveWhatsAppWebhookCommand(TextPayload), CancellationToken.None);

        Assert.Equal(2, result.Value); // one message + one status
        await repository.Received(1).AddOutboxMessageAsync(
            Arg.Is<OutboxMessage>(message => message.Type == OutboxTypes.WhatsAppInbound),
            Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task ProcessInbound_CreatesTheConversationAndQueuesTheReply()
    {
        var repository = Substitute.For<IGelyxAiRepository>();
        var workspace = Substitute.For<IWorkspaceContext>();
        var orchestrator = Substitute.For<IAgentOrchestrator>();
        var workspaceId = Guid.NewGuid();
        workspace.GetWorkspaceIdAsync(Arg.Any<CancellationToken>()).Returns(workspaceId);
        var inbound = new WhatsAppInboundMessage("wamid.IN1", "5215512345678", "Hola", DateTimeOffset.UtcNow);
        var outbox = new OutboxMessage
        {
            Type = OutboxTypes.WhatsAppInbound,
            Status = "processing",
            PayloadJson = JsonSerializer.Serialize(inbound, new JsonSerializerOptions(JsonSerializerDefaults.Web))
        };
        repository.FindOutboxMessageAsync(outbox.Id, Arg.Any<CancellationToken>()).Returns(outbox);
        repository.FindAgentAsync(workspaceId, GelyxAiAgentKeys.Commercial, Arg.Any<CancellationToken>())
            .Returns(new AgentConfig { WorkspaceId = workspaceId, Key = GelyxAiAgentKeys.Commercial, SystemPrompt = "prompt" });
        repository.FindConversationByContactAsync("whatsapp", inbound.From, Arg.Any<CancellationToken>()).Returns((Conversation?)null);
        orchestrator.RunAsync(Arg.Any<AgentRunRequest>(), Arg.Any<CancellationToken>())
            .Returns(Result.Success(new AgentReplyDto(Guid.NewGuid(), "Hola, soy Gelyx AI", [])));

        var result = await new ProcessWhatsAppInboundHandler(repository, workspace, orchestrator)
            .Handle(new ProcessWhatsAppInboundCommand(outbox.Id), CancellationToken.None);

        Assert.True(result.IsSuccess);
        await repository.Received(1).AddConversationAsync(
            Arg.Is<Conversation>(conversation => conversation.Channel == "whatsapp" && conversation.ExternalContactId == "5215512345678"),
            Arg.Any<CancellationToken>());
        await repository.Received(1).AddMessageAsync(
            Arg.Is<Message>(message => message.Role == "user" && message.ProviderMessageId == "wamid.IN1"),
            Arg.Any<CancellationToken>());
        await repository.Received(1).MarkWebhookEventAsync("whatsapp", "wamid.IN1", "processed", Arg.Any<CancellationToken>());
        await repository.Received(1).AddOutboxMessageAsync(
            Arg.Is<OutboxMessage>(message => message.Type == OutboxTypes.WhatsAppOutbound && message.PayloadJson.Contains("Hola, soy Gelyx AI")),
            Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task SendOutbound_RespectsThe24HourWindow()
    {
        var repository = Substitute.For<IGelyxAiRepository>();
        var sender = Substitute.For<IWhatsAppSender>();
        var payload = new WhatsAppOutboundMessage(Guid.NewGuid(), Guid.NewGuid(), "5215512345678", "Hola");
        var outbox = new OutboxMessage
        {
            Type = OutboxTypes.WhatsAppOutbound,
            Status = "processing",
            PayloadJson = JsonSerializer.Serialize(payload, new JsonSerializerOptions(JsonSerializerDefaults.Web))
        };
        repository.FindOutboxMessageAsync(outbox.Id, Arg.Any<CancellationToken>()).Returns(outbox);
        repository.FindConversationAsync(payload.ConversationId, payload.WorkspaceId, Arg.Any<CancellationToken>())
            .Returns(new Conversation { WorkspaceId = payload.WorkspaceId, LastInboundAt = DateTimeOffset.UtcNow.AddHours(-25) });

        var result = await new SendWhatsAppOutboundHandler(repository, sender)
            .Handle(new SendWhatsAppOutboundCommand(outbox.Id), CancellationToken.None);

        Assert.True(result.IsFailure);
        Assert.Equal("whatsapp_window_closed", result.Error.Code);
        await sender.DidNotReceive().SendTextAsync(Arg.Any<string>(), Arg.Any<string>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task SendOutbound_SendsAndReturnsTheProviderMessageId()
    {
        var repository = Substitute.For<IGelyxAiRepository>();
        var sender = Substitute.For<IWhatsAppSender>();
        var payload = new WhatsAppOutboundMessage(Guid.NewGuid(), Guid.NewGuid(), "5215512345678", "Hola");
        var outbox = new OutboxMessage
        {
            Type = OutboxTypes.WhatsAppOutbound,
            Status = "processing",
            PayloadJson = JsonSerializer.Serialize(payload, new JsonSerializerOptions(JsonSerializerDefaults.Web))
        };
        repository.FindOutboxMessageAsync(outbox.Id, Arg.Any<CancellationToken>()).Returns(outbox);
        repository.FindConversationAsync(payload.ConversationId, payload.WorkspaceId, Arg.Any<CancellationToken>())
            .Returns(new Conversation { WorkspaceId = payload.WorkspaceId, LastInboundAt = DateTimeOffset.UtcNow.AddMinutes(-5) });
        sender.SendTextAsync(payload.To, "Hola", Arg.Any<CancellationToken>()).Returns("wamid.OUT1");

        var result = await new SendWhatsAppOutboundHandler(repository, sender)
            .Handle(new SendWhatsAppOutboundCommand(outbox.Id), CancellationToken.None);

        Assert.True(result.IsSuccess);
        Assert.Equal("wamid.OUT1", result.Value);
    }
}
