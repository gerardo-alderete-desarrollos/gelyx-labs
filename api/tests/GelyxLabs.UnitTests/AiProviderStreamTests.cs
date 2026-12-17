using System.Net;
using GelyxLabs.Application.Features.GelyxAi;
using GelyxLabs.Infrastructure.Services.Ai;
using Microsoft.Extensions.Options;
using Xunit;

namespace GelyxLabs.UnitTests;

public sealed class AiProviderStreamTests
{
    private sealed class StubHandler(string body) : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken) =>
            Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK) { Content = new StringContent(body) });
    }

    private static OpenAiCompatibleProvider Provider(string body) =>
        new(new HttpClient(new StubHandler(body)) { BaseAddress = new Uri("https://ai.test/v1/") },
            Options.Create(new AiOptions { OpenAi = new OpenAiOptions { Model = "test-model" } }));

    [Fact]
    public async Task Stream_SkipsEmptyDeltasAndAssemblesToolCalls()
    {
        const string body = """
            data: {"choices":[{"delta":{"content":""}}]}

            data: {"choices":[{"delta":{"content":"Hola"}}]}

            data: {"choices":[{"delta":{"tool_calls":[{"index":0,"id":"call-1","function":{"name":"get_service_catalog","arguments":"{\"a\":"}}]}}]}

            data: {"choices":[{"delta":{"tool_calls":[{"index":0,"function":{"arguments":"1}"}}]}}]}

            data: {"usage":{"prompt_tokens":10,"completion_tokens":4}}

            data: [DONE]

            """;
        var events = new List<AiStreamEvent>();
        await foreach (var streamEvent in Provider(body).StreamAsync(
            new AiRequest("system", [new AiMessage("user", "Hola")], []), CancellationToken.None))
        {
            events.Add(streamEvent);
        }

        Assert.Equal(["Hola"], events.OfType<AiStreamEvent.TextDelta>().Select(delta => delta.Text));
        var completed = Assert.Single(events.OfType<AiStreamEvent.Completed>());
        var call = Assert.Single(completed.Response.ToolCalls);
        Assert.Equal("get_service_catalog", call.Name);
        Assert.Equal("{\"a\":1}", call.ArgumentsJson);
        Assert.Equal(new AiUsage(10, 4), completed.Response.Usage);
        Assert.Equal("Hola", completed.Response.Text);
    }

    [Fact]
    public async Task Stream_MapsRateLimitResponses()
    {
        // 402/429 from the provider become a specific error.
        var http = new HttpClient(new StatusHandler(HttpStatusCode.TooManyRequests));
        var limited = new OpenAiCompatibleProvider(http, Options.Create(new AiOptions { OpenAi = new OpenAiOptions { Model = "test-model" } }));

        var events = new List<AiStreamEvent>();
        await foreach (var streamEvent in limited.StreamAsync(new AiRequest(null, [new AiMessage("user", "Hola")], []), CancellationToken.None))
        {
            events.Add(streamEvent);
        }

        var failed = Assert.Single(events.OfType<AiStreamEvent.Failed>());
        Assert.Equal("ai_provider_rate_limited", failed.Error.Code);
    }

    private sealed class StatusHandler(HttpStatusCode status) : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken) =>
            Task.FromResult(new HttpResponseMessage(status));
    }
}
