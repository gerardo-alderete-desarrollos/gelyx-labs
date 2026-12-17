using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using GelyxLabs.Api;
using GelyxLabs.Application.Features.GelyxAi;
using GelyxLabs.Domain.Common;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.DependencyInjection;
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
            builder.ConfigureServices(services =>
            {
                services.RemoveAll<IAIProvider>();
                services.AddSingleton<IAIProvider, StubAiProvider>();
            }));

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
    public async Task Chat_RequiresAuthentication()
    {
        using var factory = AiFactory();
        var anonymous = factory.CreateClient();
        var response = await anonymous.PostAsJsonAsync("/api/v1/gelyx-ai/chat", new { agentKey = GelyxAiAgentKeys.Commercial, message = "Hola" });
        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }
}
