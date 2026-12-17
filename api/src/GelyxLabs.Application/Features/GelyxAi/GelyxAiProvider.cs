namespace GelyxLabs.Application.Features.GelyxAi;

using GelyxLabs.Domain.Common;
using GelyxLabs.Domain.Errors;

public sealed record AiToolCall(string Id, string Name, string ArgumentsJson);

public sealed record AiMessage(
    string Role,
    string Content,
    string? ToolCallId = null,
    string? ToolName = null,
    IReadOnlyList<AiToolCall>? ToolCalls = null);

public sealed record AiToolDefinition(string Name, string Description, string ParametersJsonSchema);

public sealed record AiRequest(
    string? SystemPrompt,
    IReadOnlyList<AiMessage> Messages,
    IReadOnlyList<AiToolDefinition> Tools,
    string? Model = null,
    decimal? Temperature = null);

public sealed record AiUsage(int InputTokens, int OutputTokens)
{
    public static readonly AiUsage Empty = new(0, 0);

    public static AiUsage operator +(AiUsage left, AiUsage right) =>
        new(left.InputTokens + right.InputTokens, left.OutputTokens + right.OutputTokens);
}

public sealed record AiResponse(string? Text, IReadOnlyList<AiToolCall> ToolCalls, AiUsage Usage);

public abstract record AiStreamEvent
{
    public sealed record TextDelta(string Text) : AiStreamEvent;

    public sealed record Failed(Error Error) : AiStreamEvent;

    public sealed record Completed(AiResponse Response) : AiStreamEvent;
}

/// <summary>Single gateway to the language model. Implementations live in Infrastructure.</summary>
public interface IAIProvider
{
    string Name { get; }

    Task<Result<AiResponse>> CompleteAsync(AiRequest request, CancellationToken cancellationToken);

    /// <summary>Streams text deltas and ends with a <see cref="AiStreamEvent.Completed"/> (or Failed) event.</summary>
    IAsyncEnumerable<AiStreamEvent> StreamAsync(AiRequest request, CancellationToken cancellationToken);
}

/// <summary>Estimates the cost of a request from the configured per-million token prices.</summary>
public interface IAiPricing
{
    decimal EstimateCostUsd(string model, AiUsage usage);
}

public static class AiProviderError
{
    public static readonly Error NotConfigured = new("ai_provider_not_configured", "The AI provider is not configured.");
    public static readonly Error RequestFailed = new("ai_provider_request_failed", "The AI provider request failed.");
    public static readonly Error InvalidResponse = new("ai_provider_invalid_response", "The AI provider returned an invalid response.");
    public static readonly Error RateLimited = new("ai_provider_rate_limited", "The AI provider is rate limited. Try again in a moment.");
}
