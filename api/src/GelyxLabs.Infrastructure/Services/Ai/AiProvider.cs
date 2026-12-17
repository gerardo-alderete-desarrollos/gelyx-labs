namespace GelyxLabs.Infrastructure.Services.Ai;

using GelyxLabs.Application.Features.GelyxAi;
using GelyxLabs.Domain.Common;
using GelyxLabs.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Caching.Memory;
using Microsoft.Extensions.Options;
using System.Net.Http.Headers;
using System.Net.Http.Json;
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

    public int TimeoutSeconds { get; set; } = 60;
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

        using var httpRequest = new HttpRequestMessage(HttpMethod.Post, $"{settings.BaseUrl.TrimEnd('/')}/chat/completions")
        {
            Content = JsonContent.Create(payload, options: JsonOptions)
        };
        if (!string.IsNullOrWhiteSpace(settings.ApiKey))
            httpRequest.Headers.Authorization = new AuthenticationHeaderValue("Bearer", settings.ApiKey);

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
