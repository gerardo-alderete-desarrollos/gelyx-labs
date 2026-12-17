using System.Net;
using System.Text;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using GelyxLabs.Api;
using GelyxLabs.Application.Features.GelyxAi;
using GelyxLabs.Domain.Common;
using GelyxLabs.Domain.Entities;
using GelyxLabs.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Xunit;

namespace GelyxLabs.IntegrationTests;

[Collection("Database")]
public class GelyxAiIntegrationTests
{
    private readonly DatabaseFixture _fixture;

    public GelyxAiIntegrationTests(DatabaseFixture fixture)
    {
        _fixture = fixture;
    }

    private sealed class StubAiProvider : IAIProvider
    {
        public string Name => "stub";
        public Task<Result<AiResponse>> CompleteAsync(AiRequest request, CancellationToken cancellationToken) =>
            Task.FromResult(Result.Success(new AiResponse("Respuesta de prueba del agente.", [], new AiUsage(7, 5))));

        public async IAsyncEnumerable<AiStreamEvent> StreamAsync(AiRequest request, [System.Runtime.CompilerServices.EnumeratorCancellation] CancellationToken cancellationToken)
        {
            await Task.CompletedTask;
            yield return new AiStreamEvent.TextDelta("Respuesta de prueba ");
            yield return new AiStreamEvent.TextDelta("del agente.");
            yield return new AiStreamEvent.Completed(new AiResponse("Respuesta de prueba del agente.", [], new AiUsage(7, 5)));
        }
    }

    private WebApplicationFactory<Program> AiFactory() =>
        _fixture.Factory.WithWebHostBuilder(builder =>
        {
            builder.ConfigureAppConfiguration((_, configuration) =>
                configuration.AddInMemoryCollection(new Dictionary<string, string?>
                {
                    ["WhatsApp:AppSecret"] = "test-secret",
                    ["WhatsApp:VerifyToken"] = "test-verify",
                    ["WhatsApp:AccessToken"] = "test-token",
                    ["WhatsApp:PhoneNumberId"] = "123456"
                }));
            builder.ConfigureServices(services =>
            {
                services.RemoveAll<IAIProvider>();
                services.AddSingleton<IAIProvider, StubAiProvider>();
            });
        });

    private static async Task<HttpClient> AdminClientAsync(WebApplicationFactory<Program> factory)
    {
        var client = factory.CreateClient();
        var login = await client.PostAsJsonAsync("/api/v1/auth/login", new { email = "admin@test.com", password = "TestAdmin123!" });
        login.EnsureSuccessStatusCode();
        using var document = JsonDocument.Parse(await login.Content.ReadAsStringAsync());
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", document.RootElement.GetProperty("accessToken").GetString());
        return client;
    }

    private static async Task<JsonElement> JsonAsync(HttpResponseMessage response)
    {
        var text = await response.Content.ReadAsStringAsync();
        try
        {
            return JsonDocument.Parse(text).RootElement.Clone();
        }
        catch (JsonException)
        {
            throw new InvalidOperationException($"Invalid JSON ({(int)response.StatusCode}): {text} | headers: {string.Join("; ", response.Headers.Select(h => $"{h.Key}={string.Join(",", h.Value)}"))}");
        }
    }

    [Fact]
    public async Task AgentsChatKnowledgeAndAdminEndpoints_WorkEndToEnd()
    {
        using var factory = AiFactory();
        var admin = await AdminClientAsync(factory);

        // Seeded agents (workspace gelyx-labs).
        var agents = await JsonAsync(await admin.GetAsync("/api/v1/gelyx-ai/agents"));
        Assert.Equal(2, agents.GetArrayLength());
        var commercial = agents.EnumerateArray().Single(agent => agent.GetProperty("key").GetString() == GelyxAiAgentKeys.Commercial);
        Assert.Contains("get_service_catalog", commercial.GetProperty("tools").EnumerateArray().Select(tool => tool.GetString()));

        // Update the agent instructions.
        var update = await admin.PutAsJsonAsync("/api/v1/gelyx-ai/agents/commercial", new
        {
            systemPrompt = "Nuevo prompt del agente comercial.",
            model = (string?)null,
            temperature = 0.2,
            maxToolIterations = 4,
            tools = new[] { "get_service_catalog" }
        });
        Assert.Equal(HttpStatusCode.OK, update.StatusCode);
        Assert.Equal("Nuevo prompt del agente comercial.", (await JsonAsync(update)).GetProperty("systemPrompt").GetString());

        // Chat through the orchestrator with the stubbed provider.
        var chat = await admin.PostAsJsonAsync("/api/v1/gelyx-ai/chat", new { agentKey = GelyxAiAgentKeys.Commercial, conversationId = (string?)null, message = "Hola, quiero una página web" });
        Assert.Equal(HttpStatusCode.OK, chat.StatusCode);
        var chatBody = await JsonAsync(chat);
        Assert.Equal("Respuesta de prueba del agente.", chatBody.GetProperty("reply").GetString());
        var conversationId = chatBody.GetProperty("conversationId").GetString();

        // The conversation and both messages are persisted.
        var conversations = await JsonAsync(await admin.GetAsync("/api/v1/gelyx-ai/conversations"));
        Assert.Contains(conversations.GetProperty("items").EnumerateArray(), item => item.GetProperty("id").GetString() == conversationId);
        var detail = await JsonAsync(await admin.GetAsync($"/api/v1/gelyx-ai/conversations/{conversationId}"));
        var messages = detail.GetProperty("messages").EnumerateArray().ToArray();
        Assert.Contains(messages, message => message.GetProperty("role").GetString() == "user");
        Assert.Contains(messages, message => message.GetProperty("role").GetString() == "assistant");

        // Knowledge base: create and list.
        var knowledge = await admin.PostAsJsonAsync("/api/v1/gelyx-ai/knowledge", new { title = "FAQ de prueba", content = "Pregunta: ¿Cuánto cuesta?\n\nRespuesta: depende del alcance.\n\nPregunta: ¿En cuánto tiempo?\n\nRespuesta: 2 a 4 semanas." });
        Assert.Equal(HttpStatusCode.Created, knowledge.StatusCode);
        var list = await JsonAsync(await admin.GetAsync("/api/v1/gelyx-ai/knowledge"));
        Assert.Contains(list.EnumerateArray(), document => document.GetProperty("title").GetString() == "FAQ de prueba" && document.GetProperty("chunks").GetInt32() > 0);
    }

    [Fact]
    public async Task PublicChat_StreamsTheReplyAndKeepsTheConversation()
    {
        using var factory = AiFactory();
        var visitor = factory.CreateClient();

        var first = await visitor.PostAsJsonAsync("/api/v1/public/gelyx-ai/chat", new { token = (string?)null, message = "Hola, quiero una página web" });
        Assert.Equal(HttpStatusCode.OK, first.StatusCode);
        Assert.Equal("text/event-stream", first.Content.Headers.ContentType?.MediaType);
        var firstBody = await first.Content.ReadAsStringAsync();
        Assert.Contains("event: conversation", firstBody);
        Assert.Contains("event: delta", firstBody);
        Assert.Contains("event: done", firstBody);
        var token = JsonDocument.Parse(firstBody.Split("event: conversation\ndata: ")[1].Split("\n\n")[0])
            .RootElement.GetProperty("token").GetString();
        Assert.False(string.IsNullOrWhiteSpace(token));

        var admin = await AdminClientAsync(factory);
        var latestWeb = async Task<JsonElement>() =>
        {
            var list = await JsonAsync(await admin.GetAsync("/api/v1/gelyx-ai/conversations?page=1&pageSize=20"));
            var id = list.GetProperty("items").EnumerateArray()
                .First(item => item.GetProperty("channel").GetString() == "web")
                .GetProperty("id").GetString();
            return await JsonAsync(await admin.GetAsync($"/api/v1/gelyx-ai/conversations/{id}"));
        };
        var afterFirst = await latestWeb();
        Assert.Equal(2, afterFirst.GetProperty("messages").GetArrayLength());

        var second = await visitor.PostAsJsonAsync("/api/v1/public/gelyx-ai/chat", new { token, message = "¿Y cuánto cuesta?" });
        Assert.Equal(HttpStatusCode.OK, second.StatusCode);
        var afterSecond = await latestWeb();
        Assert.Equal(afterFirst.GetProperty("id").GetString(), afterSecond.GetProperty("id").GetString());
        Assert.Equal(4, afterSecond.GetProperty("messages").GetArrayLength());
    }

    [Fact]
    public async Task WhatsAppWebhook_VerifiesSignsAndDeduplicates()
    {
        using var factory = AiFactory();
        var client = factory.CreateClient();

        var verification = await client.GetAsync("/api/v1/public/gelyx-ai/whatsapp/webhook?hub.mode=subscribe&hub.verify_token=test-verify&hub.challenge=challenge-123");
        Assert.Equal(HttpStatusCode.OK, verification.StatusCode);
        Assert.Equal("challenge-123", await verification.Content.ReadAsStringAsync());
        var rejected = await client.GetAsync("/api/v1/public/gelyx-ai/whatsapp/webhook?hub.mode=subscribe&hub.verify_token=wrong&hub.challenge=x");
        Assert.Equal(HttpStatusCode.Unauthorized, rejected.StatusCode);

        const string payload = """{"entry":[{"changes":[{"value":{"messages":[{"from":"5215512345678","id":"wamid.IT1","timestamp":"1766000000","type":"text","text":{"body":"Hola"}}]}}]}]}""";
        var signature = "sha256=" + Convert.ToHexString(System.Security.Cryptography.HMACSHA256.HashData(
            Encoding.UTF8.GetBytes("test-secret"), Encoding.UTF8.GetBytes(payload))).ToLowerInvariant();

        var unsigned = await client.PostAsync("/api/v1/public/gelyx-ai/whatsapp/webhook",
            new StringContent(payload, Encoding.UTF8, "application/json"));
        Assert.Equal(HttpStatusCode.Unauthorized, unsigned.StatusCode);

        async Task<HttpResponseMessage> SignedAsync()
        {
            using var request = new HttpRequestMessage(HttpMethod.Post, "/api/v1/public/gelyx-ai/whatsapp/webhook")
            {
                Content = new StringContent(payload, Encoding.UTF8, "application/json")
            };
            request.Headers.Add("X-Hub-Signature-256", signature);
            return await client.SendAsync(request);
        }

        var first = await SignedAsync();
        Assert.Equal(HttpStatusCode.OK, first.StatusCode);
        Assert.Contains("\"queued\":1", await first.Content.ReadAsStringAsync());
        var duplicate = await SignedAsync();
        Assert.Equal(HttpStatusCode.OK, duplicate.StatusCode);
        Assert.Contains("\"queued\":0", await duplicate.Content.ReadAsStringAsync());
    }

    [Fact]
    public async Task Outbox_ClaimsPendingMessagesOnlyOnce()
    {
        using var factory = AiFactory();
        using var scope = factory.Services.CreateScope();
        var repository = scope.ServiceProvider.GetRequiredService<IGelyxAiRepository>();
        await repository.AddOutboxMessageAsync(new OutboxMessage { Type = OutboxTypes.WhatsAppInbound, PayloadJson = "{}" }, CancellationToken.None);
        await repository.SaveChangesAsync(CancellationToken.None);

        var claimed = await repository.ClaimOutboxAsync(50, CancellationToken.None);
        var mine = Assert.Single(claimed, message => message.Type == OutboxTypes.WhatsAppInbound && message.Attempts == 1);
        Assert.Equal("processing", mine.Status);

        var again = await repository.ClaimOutboxAsync(50, CancellationToken.None);
        Assert.DoesNotContain(again, message => message.Id == mine.Id);
    }

    [Fact]
    public async Task MetricsAndRetention_WorkAgainstTheDatabase()
    {
        using var factory = AiFactory();
        using var scope = factory.Services.CreateScope();
        var repository = scope.ServiceProvider.GetRequiredService<IGelyxAiRepository>();
        var context = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var workspaceId = await scope.ServiceProvider.GetRequiredService<IWorkspaceContext>().GetWorkspaceIdAsync(CancellationToken.None);
        var agent = (await repository.GetAgentsAsync(workspaceId, CancellationToken.None))[0];

        var conversation = new Conversation
        {
            WorkspaceId = workspaceId,
            AgentConfigId = agent.Id,
            Channel = "admin",
            LastMessageAt = DateTimeOffset.UtcNow.AddDays(-400)
        };
        context.AiConversations.Add(conversation);
        context.AiMessages.Add(new Message { ConversationId = conversation.Id, Role = "user", Content = "dato personal del cliente" });
        context.AiUsageRecords.Add(new AiUsageRecord { WorkspaceId = workspaceId, Provider = "test", Model = "test", InputTokens = 12, OutputTokens = 3 });
        await context.SaveChangesAsync();

        var metrics = await repository.GetAiMetricsAsync(workspaceId, DateTimeOffset.UtcNow.AddDays(-1), CancellationToken.None);
        Assert.True(metrics.InputTokens >= 12);
        Assert.True(metrics.OutputTokens >= 3);
        Assert.NotEmpty(metrics.ByDay);

        var purged = await repository.PurgeExpiredConversationsAsync(DateTimeOffset.UtcNow.AddDays(-365), CancellationToken.None);
        Assert.True(purged >= 1);
        var archived = await context.AiConversations.AsNoTracking().SingleAsync(item => item.Id == conversation.Id);
        Assert.True(archived.IsArchived);
        Assert.Equal("closed", archived.Status);
        var message = await context.AiMessages.AsNoTracking().SingleAsync(item => item.ConversationId == conversation.Id);
        Assert.DoesNotContain("dato personal", message.Content);
    }

    [Fact]
    public async Task Chat_RequiresAuthentication()
    {
        using var factory = AiFactory();
        var anonymous = factory.CreateClient();
        var response = await anonymous.PostAsJsonAsync("/api/v1/gelyx-ai/chat", new { agentKey = GelyxAiAgentKeys.Commercial, message = "Hola" });
        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }
}
