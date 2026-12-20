namespace GelyxLabs.Application.Features.GelyxAi;

using System.Diagnostics;
using System.Runtime.CompilerServices;
using System.Text.Json;
using GelyxLabs.Domain.Common;
using GelyxLabs.Domain.Errors;
using GelyxLabs.Domain.Entities;

public sealed record AgentRunRequest(Guid WorkspaceId, string AgentKey, Guid ConversationId, string UserMessage, Guid? UserId, IReadOnlySet<string>? Permissions = null, bool AllowWriteActions = false, IReadOnlyList<Guid>? ConfirmedExecutionIds = null, string? SystemHint = null);

public abstract record AgentStreamEvent
{
    public sealed record Delta(string Text) : AgentStreamEvent;

    public sealed record Completed(AgentReplyDto Reply) : AgentStreamEvent;

    public sealed record Failed(Error Error) : AgentStreamEvent;
}

public interface IAgentOrchestrator
{
    Task<Result<AgentReplyDto>> RunAsync(AgentRunRequest request, CancellationToken cancellationToken);

    /// <summary>Same turn as RunAsync but forwarding the provider text deltas as they arrive.</summary>
    IAsyncEnumerable<AgentStreamEvent> RunStreamAsync(AgentRunRequest request, CancellationToken cancellationToken);
}

/// <summary>
/// Drives one agent turn: loads context, calls the provider, executes allowed tools
/// and persists messages, usage and tool executions. The model never touches the database.
/// </summary>
public sealed class AgentOrchestrator(IGelyxAiRepository repository, IAIProvider provider, IAiToolRegistry tools, IAiPricing? pricing = null) : IAgentOrchestrator
{
    public const int HistoryLimit = 30;
    private const int MaxStoredToolResult = 4000;
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);

    public async Task<Result<AgentReplyDto>> RunAsync(AgentRunRequest request, CancellationToken cancellationToken)
    {
        await foreach (var streamEvent in RunCoreAsync(request, CompleteAsEventsAsync, cancellationToken))
        {
            if (streamEvent is AgentStreamEvent.Completed completed) return Result.Success(completed.Reply);
            if (streamEvent is AgentStreamEvent.Failed failed) return Result.Failure<AgentReplyDto>(failed.Error);
        }
        return Result.Failure<AgentReplyDto>(AiProviderError.InvalidResponse);
    }

    public IAsyncEnumerable<AgentStreamEvent> RunStreamAsync(AgentRunRequest request, CancellationToken cancellationToken) =>
        RunCoreAsync(request, (aiRequest, token) => provider.StreamAsync(aiRequest, token), cancellationToken);

    private async IAsyncEnumerable<AiStreamEvent> CompleteAsEventsAsync(AiRequest request, [EnumeratorCancellation] CancellationToken cancellationToken)
    {
        var result = await provider.CompleteAsync(request, cancellationToken);
        if (result.IsFailure)
        {
            yield return new AiStreamEvent.Failed(result.Error);
            yield break;
        }
        yield return new AiStreamEvent.Completed(result.Value);
    }

    private async IAsyncEnumerable<AgentStreamEvent> RunCoreAsync(
        AgentRunRequest request,
        Func<AiRequest, CancellationToken, IAsyncEnumerable<AiStreamEvent>> callProvider,
        [EnumeratorCancellation] CancellationToken cancellationToken)
    {
        var agent = await repository.FindAgentAsync(request.WorkspaceId, request.AgentKey, cancellationToken);
        if (agent is null)
        {
            yield return new AgentStreamEvent.Failed(GelyxAiError.AgentNotFound);
            yield break;
        }
        var conversation = await repository.FindConversationAsync(request.ConversationId, request.WorkspaceId, cancellationToken);
        if (conversation is null)
        {
            yield return new AgentStreamEvent.Failed(GelyxAiError.ConversationNotFound);
            yield break;
        }
        var text = request.UserMessage.Trim();
        if (text.Length == 0)
        {
            yield return new AgentStreamEvent.Failed(GelyxAiError.EmptyMessage);
            yield break;
        }

        var history = await repository.GetMessagesAsync(conversation.Id, HistoryLimit, cancellationToken);
        var userMessage = new Message { ConversationId = conversation.Id, Role = "user", Content = text };
        await repository.AddMessageAsync(userMessage, cancellationToken);
        conversation.LastMessageAt = userMessage.CreatedAt;

        var enabledKeys = await repository.GetEnabledToolKeysAsync(agent.Id, cancellationToken);
        var toolLimits = await repository.GetToolLimitsAsync(agent.Id, cancellationToken);
        var confirmationRequired = await repository.GetConfirmationRequiredToolsAsync(agent.Id, cancellationToken);
        var definitions = tools.GetDefinitions(enabledKeys);
        var working = history.Select(message => new AiMessage(message.Role, message.Content)).ToList();
        working.Add(new AiMessage("user", text));

        var toolContext = new AiToolContext(request.WorkspaceId, conversation.Id, request.UserId, conversation.Channel, request.Permissions, request.AllowWriteActions);
        var toolsUsed = new List<string>();
        var pendingActions = new List<PendingToolActionDto>();

        // Actions the user confirmed from the UI are executed with their stored arguments.
        foreach (var executionId in request.ConfirmedExecutionIds ?? [])
        {
            var execution = await repository.FindToolExecutionAsync(executionId, cancellationToken);
            if (execution is null || execution.ConversationId != conversation.Id || execution.Status != "pending_confirmation") continue;
            var confirmedAt = Stopwatch.GetTimestamp();
            var confirmed = await tools.ExecuteAsync(execution.ToolKey, execution.ArgumentsJson, enabledKeys, toolContext, cancellationToken);
            execution.Status = confirmed.IsSuccess ? "success" : "error";
            execution.ResultJson = confirmed.IsSuccess ? Truncate(confirmed.Value, MaxStoredToolResult) : null;
            execution.ErrorCode = confirmed.IsSuccess ? null : confirmed.Error.Code;
            execution.DurationMs = Milliseconds(confirmedAt);
            working.Add(new AiMessage("user",
                $"[Acción confirmada por el usuario] {execution.ToolKey} → {(confirmed.IsSuccess ? confirmed.Value : $"{{\"error\":\"{confirmed.Error.Code}\"}}")}"));
        }
        var usage = AiUsage.Empty;
        var startedAt = Stopwatch.GetTimestamp();

        for (var iteration = 0; iteration < Math.Max(agent.MaxToolIterations, 1); iteration++)
        {
            AiResponse? completion = null;
            var providerFailed = false;
            await foreach (var providerEvent in callProvider(
                new AiRequest(
                    request.SystemHint is { Length: > 0 } hint ? $"{agent.SystemPrompt}\n\n{hint}" : agent.SystemPrompt,
                    working, definitions, agent.Model, agent.Temperature),
                cancellationToken))
            {
                switch (providerEvent)
                {
                    case AiStreamEvent.TextDelta delta:
                        yield return new AgentStreamEvent.Delta(delta.Text);
                        break;
                    case AiStreamEvent.Failed failed:
                        providerFailed = true;
                        await repository.SaveChangesAsync(cancellationToken);
                        yield return new AgentStreamEvent.Failed(failed.Error);
                        break;
                    case AiStreamEvent.Completed completed:
                        completion = completed.Response;
                        break;
                }
                if (providerFailed) yield break;
            }

            if (completion is null)
            {
                yield return new AgentStreamEvent.Failed(AiProviderError.InvalidResponse);
                yield break;
            }

            usage += completion.Usage;
            if (completion.ToolCalls.Count == 0)
            {
                var reply = (completion.Text ?? string.Empty).Trim();
                await repository.AddMessageAsync(new Message
                {
                    ConversationId = conversation.Id,
                    Role = "assistant",
                    Content = reply,
                    InputTokens = completion.Usage.InputTokens,
                    OutputTokens = completion.Usage.OutputTokens
                }, cancellationToken);
                await repository.AddUsageAsync(new AiUsageRecord
                {
                    WorkspaceId = request.WorkspaceId,
                    ConversationId = conversation.Id,
                    AgentConfigId = agent.Id,
                    Provider = provider.Name,
                    Model = agent.Model ?? "default",
                    InputTokens = usage.InputTokens,
                    OutputTokens = usage.OutputTokens,
                    DurationMs = Milliseconds(startedAt),
                    EstimatedCostUsd = pricing?.EstimateCostUsd(agent.Model ?? "default", usage) ?? 0m
                }, cancellationToken);
                await repository.SaveChangesAsync(cancellationToken);
                yield return new AgentStreamEvent.Completed(new AgentReplyDto(conversation.Id, reply, toolsUsed,
                    pendingActions.Count > 0 ? pendingActions.ToArray() : null));
                yield break;
            }

            working.Add(new AiMessage("assistant", completion.Text ?? string.Empty, ToolCalls: completion.ToolCalls));
            foreach (var toolCall in completion.ToolCalls)
            {
                var toolStartedAt = Stopwatch.GetTimestamp();
                if (toolLimits.TryGetValue(toolCall.Name, out var maxCalls) && maxCalls > 0 &&
                    await repository.CountToolExecutionsAsync(conversation.Id, toolCall.Name, cancellationToken) >= maxCalls)
                {
                    await repository.AddToolExecutionAsync(new ToolExecution
                    {
                        ConversationId = conversation.Id,
                        ToolKey = toolCall.Name,
                        ArgumentsJson = Truncate(toolCall.ArgumentsJson, MaxStoredToolResult),
                        Status = "denied",
                        ErrorCode = "gelyx_ai_tool_limit",
                        DurationMs = Milliseconds(toolStartedAt)
                    }, cancellationToken);
                    working.Add(new AiMessage("tool",
                        JsonSerializer.Serialize(new { error = "gelyx_ai_tool_limit" }, JsonOptions),
                        ToolCallId: toolCall.Id, ToolName: toolCall.Name));
                    continue;
                }

                if (confirmationRequired.Contains(toolCall.Name) && !request.AllowWriteActions)
                {
                    // The human must confirm each action from the UI; the model cannot decide it.
                    var pendingExecution = new ToolExecution
                    {
                        ConversationId = conversation.Id,
                        ToolKey = toolCall.Name,
                        ArgumentsJson = Truncate(toolCall.ArgumentsJson, MaxStoredToolResult),
                        Status = "pending_confirmation",
                        ErrorCode = "human_confirmation_required",
                        DurationMs = Milliseconds(toolStartedAt)
                    };
                    await repository.AddToolExecutionAsync(pendingExecution, cancellationToken);
                    pendingActions.Add(new PendingToolActionDto(pendingExecution.Id, toolCall.Name, toolCall.ArgumentsJson));
                    working.Add(new AiMessage("tool",
                        JsonSerializer.Serialize(new { status = "pending_user_confirmation" }, JsonOptions),
                        ToolCallId: toolCall.Id, ToolName: toolCall.Name));
                    continue;
                }

                var result = await tools.ExecuteAsync(toolCall.Name, toolCall.ArgumentsJson, enabledKeys, toolContext, cancellationToken);
                // Only successful tools are reported as used (denied tools stay in ToolExecution).
                if (result.IsSuccess) toolsUsed.Add(toolCall.Name);
                await repository.AddToolExecutionAsync(new ToolExecution
                {
                    ConversationId = conversation.Id,
                    ToolKey = toolCall.Name,
                    ArgumentsJson = Truncate(toolCall.ArgumentsJson, MaxStoredToolResult),
                    ResultJson = result.IsSuccess ? Truncate(result.Value, MaxStoredToolResult) : null,
                    Status = result.IsSuccess ? "success" : "error",
                    ErrorCode = result.IsSuccess ? null : result.Error.Code,
                    DurationMs = Milliseconds(toolStartedAt)
                }, cancellationToken);
                working.Add(new AiMessage(
                    "tool",
                    result.IsSuccess ? result.Value : JsonSerializer.Serialize(new { error = result.Error.Code }, JsonOptions),
                    ToolCallId: toolCall.Id,
                    ToolName: toolCall.Name));
            }

            await repository.SaveChangesAsync(cancellationToken);
        }

        yield return new AgentStreamEvent.Failed(GelyxAiError.ToolLoopLimit);
    }

    private static long Milliseconds(long startedAt) => (long)Stopwatch.GetElapsedTime(startedAt).TotalMilliseconds;

    private static string Truncate(string value, int max) => value.Length <= max ? value : value[..max] + "…";
}
