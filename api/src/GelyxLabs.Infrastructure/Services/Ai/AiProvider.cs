namespace GelyxLabs.Infrastructure.Services.Ai;

using GelyxLabs.Application.Features.GelyxAi;
using GelyxLabs.Domain.Common;
using GelyxLabs.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Caching.Memory;
using Microsoft.Extensions.Options;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Runtime.CompilerServices;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;

public sealed class AiOptions
{
    public const string SectionName = "Ai";

    /// <summary>Workspace used by this deployment; the first version only has Gelyx Labs.</summary>
    public string WorkspaceSlug { get; set; } = "gelyx-labs";

    public OpenAiOptions OpenAi { get; set; } = new();
}

/// <summary>OpenAI-compatible endpoint settings (OpenAI, Ollama, OpenRouter, Gemini compatible API…).</summary>
public sealed class OpenAiOptions
{
    public string BaseUrl { get; set; } = "https://api.openai.com/v1";

    public string? ApiKey { get; set; }

    public string Model { get; set; } = string.Empty;

    /// <summary>Zero means the provider default (the field is not sent).</summary>
    public int MaxOutputTokens { get; set; }

    /// <summary>Cost estimation only; zero with free models.</summary>
    public decimal InputPricePerMillionTokens { get; set; }

    public decimal OutputPricePerMillionTokens { get; set; }

    public int TimeoutSeconds { get; set; } = 60;
}

public sealed class AiPricing(IOptions<AiOptions> options) : IAiPricing
{
    public decimal EstimateCostUsd(string model, AiUsage usage)
    {
        var settings = options.Value.OpenAi;
        return Math.Round(
            usage.InputTokens / 1_000_000m * settings.InputPricePerMillionTokens +
            usage.OutputTokens / 1_000_000m * settings.OutputPricePerMillionTokens, 6);
    }
}

/// <summary>Resolves the workspace of the current request on the server (never from client input).</summary>
public sealed class WorkspaceContext(AppDbContext context, IOptions<AiOptions> options, IMemoryCache cache) : IWorkspaceContext
{
    private const string CacheKey = "gelyx-ai:workspace-id";

    public async Task<Guid> GetWorkspaceIdAsync(CancellationToken cancellationToken)
    {
        if (cache.TryGetValue(CacheKey, out Guid cached)) return cached;
        var slug = options.Value.WorkspaceSlug;
        var id = await context.Workspaces.AsNoTracking()
            .Where(workspace => workspace.Slug == slug && workspace.IsActive)
            .Select(workspace => workspace.Id)
            .SingleOrDefaultAsync(cancellationToken);
        if (id == Guid.Empty) throw new InvalidOperationException($"Gelyx AI workspace '{slug}' is not configured.");
        cache.Set(CacheKey, id, TimeSpan.FromMinutes(10));
        return id;
    }
}

/// <summary>OpenAI-compatible chat completions client with function calling.</summary>
public sealed class OpenAiCompatibleProvider(HttpClient http, IOptions<AiOptions> options) : IAIProvider
{
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);

    public string Name => "openai-compatible";

    public async Task<Result<AiResponse>> CompleteAsync(AiRequest request, CancellationToken cancellationToken)
    {
        var settings = options.Value.OpenAi;
        if (string.IsNullOrWhiteSpace(settings.Model))
            return Result.Failure<AiResponse>(AiProviderError.NotConfigured);

        using var httpRequest = CreateRequest(request, settings, stream: false);
        try
        {
            using var response = await http.SendAsync(httpRequest, cancellationToken);
            if ((int)response.StatusCode is 402 or 429)
                return Result.Failure<AiResponse>(AiProviderError.RateLimited);
            if (!response.IsSuccessStatusCode)
                return Result.Failure<AiResponse>(AiProviderError.RequestFailed);
            var body = await response.Content.ReadFromJsonAsync<ChatCompletionResponse>(JsonOptions, cancellationToken);
            var choice = body?.Choices?.FirstOrDefault();
            if (choice is null) return Result.Failure<AiResponse>(AiProviderError.InvalidResponse);

            var toolCalls = choice.Message.ToolCalls?
                .Select(call => new AiToolCall(call.Id ?? Guid.NewGuid().ToString("N"), call.Function.Name, call.Function.Arguments ?? "{}"))
                .ToArray() ?? [];
            return Result.Success(new AiResponse(
                choice.Message.Content,
                toolCalls,
                new AiUsage(body?.Usage?.PromptTokens ?? 0, body?.Usage?.CompletionTokens ?? 0)));
        }
        catch (Exception exception) when (exception is HttpRequestException or TaskCanceledException or JsonException)
        {
            return Result.Failure<AiResponse>(AiProviderError.RequestFailed);
        }
    }

    public async IAsyncEnumerable<AiStreamEvent> StreamAsync(AiRequest request, [EnumeratorCancellation] CancellationToken cancellationToken)
    {
        var settings = options.Value.OpenAi;
        if (string.IsNullOrWhiteSpace(settings.Model))
        {
            yield return new AiStreamEvent.Failed(AiProviderError.NotConfigured);
            yield break;
        }

        using var httpRequest = CreateRequest(request, settings, stream: true);
        HttpResponseMessage? response = null;
        var failed = false;
        try
        {
            response = await http.SendAsync(httpRequest, HttpCompletionOption.ResponseHeadersRead, cancellationToken);
        }
        catch (Exception exception) when (exception is HttpRequestException or TaskCanceledException)
        {
            failed = true;
        }
        using (response)
        {
            if (failed || response is null)
            {
                yield return new AiStreamEvent.Failed(AiProviderError.RequestFailed);
                yield break;
            }
            if ((int)response.StatusCode is 402 or 429)
            {
                yield return new AiStreamEvent.Failed(AiProviderError.RateLimited);
                yield break;
            }
            if (!response.IsSuccessStatusCode)
            {
                yield return new AiStreamEvent.Failed(AiProviderError.RequestFailed);
                yield break;
            }

            using var stream = await response.Content.ReadAsStreamAsync(cancellationToken);
            using var reader = new StreamReader(stream);
            var content = new StringBuilder();
            var calls = new SortedDictionary<int, ToolCallAccumulator>();
            var usage = AiUsage.Empty;

            while (true)
            {
                string? line = null;
                var readFailed = false;
                try
                {
                    line = await reader.ReadLineAsync(cancellationToken);
                }
                catch (Exception exception) when (exception is HttpRequestException or IOException or TaskCanceledException)
                {
                    readFailed = true;
                }
                if (readFailed)
                {
                    yield return new AiStreamEvent.Failed(AiProviderError.RequestFailed);
                    yield break;
                }
                if (line is null) break;
                if (!line.StartsWith("data:", StringComparison.Ordinal)) continue;
                var payload = line[5..].Trim();
                if (payload.Length == 0) continue;
                if (payload == "[DONE]") break;

                JsonDocument? document = null;
                try
                {
                    document = JsonDocument.Parse(payload);
                }
                catch (JsonException)
                {
                    continue;
                }
                using (document)
                {
                    var root = document.RootElement;
                    if (root.TryGetProperty("usage", out var usageElement) && usageElement.ValueKind == JsonValueKind.Object)
                    {
                        usage = new AiUsage(
                            usageElement.TryGetProperty("prompt_tokens", out var prompt) && prompt.ValueKind == JsonValueKind.Number ? prompt.GetInt32() : 0,
                            usageElement.TryGetProperty("completion_tokens", out var completion) && completion.ValueKind == JsonValueKind.Number ? completion.GetInt32() : 0);
                    }
                    if (!root.TryGetProperty("choices", out var choices) || choices.ValueKind != JsonValueKind.Array || choices.GetArrayLength() == 0) continue;
                    if (!choices[0].TryGetProperty("delta", out var delta)) continue;

                    if (delta.TryGetProperty("content", out var contentElement) && contentElement.ValueKind == JsonValueKind.String)
                    {
                        var text = contentElement.GetString()!;
                        content.Append(text);
                        // Reasoning models send many empty content chunks; do not forward them.
                        if (text.Length > 0) yield return new AiStreamEvent.TextDelta(text);
                    }
                    if (delta.TryGetProperty("tool_calls", out var toolCalls) && toolCalls.ValueKind == JsonValueKind.Array)
                    {
                        foreach (var toolCall in toolCalls.EnumerateArray())
                        {
                            var index = toolCall.TryGetProperty("index", out var indexElement) && indexElement.ValueKind == JsonValueKind.Number ? indexElement.GetInt32() : 0;
                            if (!calls.TryGetValue(index, out var accumulator))
                            {
                                accumulator = new ToolCallAccumulator();
                                calls[index] = accumulator;
                            }
                            if (toolCall.TryGetProperty("id", out var idElement) && idElement.ValueKind == JsonValueKind.String)
                                accumulator.Id = idElement.GetString();
                            if (toolCall.TryGetProperty("function", out var function))
                            {
                                if (function.TryGetProperty("name", out var nameElement) && nameElement.ValueKind == JsonValueKind.String)
                                    accumulator.Name.Append(nameElement.GetString());
                                if (function.TryGetProperty("arguments", out var argumentsElement) && argumentsElement.ValueKind == JsonValueKind.String)
                                    accumulator.Arguments.Append(argumentsElement.GetString());
                            }
                        }
                    }
                }
            }

            var toolCallList = calls.Values
                .Where(call => call.Name.Length > 0)
                .Select(call => new AiToolCall(
                    string.IsNullOrWhiteSpace(call.Id) ? Guid.NewGuid().ToString("N") : call.Id!,
                    call.Name.ToString(),
                    call.Arguments.Length == 0 ? "{}" : call.Arguments.ToString()))
                .ToArray();
            yield return new AiStreamEvent.Completed(new AiResponse(content.Length > 0 ? content.ToString() : null, toolCallList, usage));
        }
    }

    private HttpRequestMessage CreateRequest(AiRequest request, OpenAiOptions settings, bool stream)
    {
        var messages = new List<object>();
        if (!string.IsNullOrWhiteSpace(request.SystemPrompt))
            messages.Add(new { role = "system", content = request.SystemPrompt });
        foreach (var message in request.Messages)
        {
            if (message.Role == "assistant" && message.ToolCalls is { Count: > 0 })
            {
                messages.Add(new
                {
                    role = "assistant",
                    content = string.IsNullOrEmpty(message.Content) ? null : message.Content,
                    tool_calls = message.ToolCalls.Select(call => new
                    {
                        id = call.Id,
                        type = "function",
                        function = new { name = call.Name, arguments = call.ArgumentsJson }
                    })
                });
            }
            else if (message.Role == "tool")
            {
                messages.Add(new { role = "tool", tool_call_id = message.ToolCallId, content = message.Content });
            }
            else
            {
                messages.Add(new { role = message.Role, content = message.Content });
            }
        }

        var payload = new Dictionary<string, object?>
        {
            ["model"] = request.Model ?? settings.Model,
            ["messages"] = messages
        };
        // Optional: some free OpenAI-compatible gateways reject the request when max_tokens is sent.
        if (settings.MaxOutputTokens > 0) payload["max_tokens"] = settings.MaxOutputTokens;
        if (request.Temperature is { } temperature) payload["temperature"] = temperature;
        if (request.Tools.Count > 0)
        {
            payload["tools"] = request.Tools.Select(tool => new
            {
                type = "function",
                function = new { name = tool.Name, description = tool.Description, parameters = JsonDocument.Parse(tool.ParametersJsonSchema) }
            }).ToArray();
        }
        if (stream) payload["stream"] = true;

        var httpRequest = new HttpRequestMessage(HttpMethod.Post, $"{settings.BaseUrl.TrimEnd('/')}/chat/completions")
        {
            Content = JsonContent.Create(payload, options: JsonOptions)
        };
        if (!string.IsNullOrWhiteSpace(settings.ApiKey))
            httpRequest.Headers.Authorization = new AuthenticationHeaderValue("Bearer", settings.ApiKey);
        return httpRequest;
    }

    private sealed class ToolCallAccumulator
    {
        public string? Id { get; set; }
        public StringBuilder Name { get; } = new();
        public StringBuilder Arguments { get; } = new();
    }

    private sealed record ChatCompletionResponse([property: JsonPropertyName("choices")] List<Choice>? Choices, [property: JsonPropertyName("usage")] Usage? Usage);
    private sealed record Choice([property: JsonPropertyName("message")] ResponseMessage Message);
    private sealed record ResponseMessage(
        [property: JsonPropertyName("content")] string? Content,
        [property: JsonPropertyName("tool_calls")] List<ToolCall>? ToolCalls);
    private sealed record ToolCall(
        [property: JsonPropertyName("id")] string? Id,
        [property: JsonPropertyName("function")] FunctionCall Function);
    private sealed record FunctionCall(
        [property: JsonPropertyName("name")] string Name,
        [property: JsonPropertyName("arguments")] string? Arguments);
    private sealed record Usage(
        [property: JsonPropertyName("prompt_tokens")] int PromptTokens,
        [property: JsonPropertyName("completion_tokens")] int CompletionTokens);
}
