namespace GelyxLabs.Application.Features.GelyxAi;

using System.Diagnostics;
using System.Text.Json;
using GelyxLabs.Domain.Common;
using GelyxLabs.Domain.Entities;

public sealed record AgentRunRequest(Guid WorkspaceId, string AgentKey, Guid ConversationId, string UserMessage, Guid? UserId);

public interface IAgentOrchestrator
{
    Task<Result<AgentReplyDto>> RunAsync(AgentRunRequest request, CancellationToken cancellationToken);
}

/// <summary>
/// Drives one agent turn: loads context, calls the provider, executes allowed tools
/// and persists messages, usage and tool executions. The model never touches the database.
/// </summary>
public sealed class AgentOrchestrator(IGelyxAiRepository repository, IAIProvider provider, IAiToolRegistry tools) : IAgentOrchestrator
{
    public const int HistoryLimit = 30;
    private const int MaxStoredToolResult = 4000;
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);

    public async Task<Result<AgentReplyDto>> RunAsync(AgentRunRequest request, CancellationToken cancellationToken)
    {
        var agent = await repository.FindAgentAsync(request.WorkspaceId, request.AgentKey, cancellationToken);
        if (agent is null) return Result.Failure<AgentReplyDto>(GelyxAiError.AgentNotFound);
        var conversation = await repository.FindConversationAsync(request.ConversationId, request.WorkspaceId, cancellationToken);
        if (conversation is null) return Result.Failure<AgentReplyDto>(GelyxAiError.ConversationNotFound);
        var text = request.UserMessage.Trim();
        if (text.Length == 0) return Result.Failure<AgentReplyDto>(GelyxAiError.EmptyMessage);

        var history = await repository.GetMessagesAsync(conversation.Id, HistoryLimit, cancellationToken);
        var userMessage = new Message { ConversationId = conversation.Id, Role = "user", Content = text };
        await repository.AddMessageAsync(userMessage, cancellationToken);
        conversation.LastMessageAt = userMessage.CreatedAt;

        var enabledKeys = await repository.GetEnabledToolKeysAsync(agent.Id, cancellationToken);
        var definitions = tools.GetDefinitions(enabledKeys);
        var working = history.Select(message => new AiMessage(message.Role, message.Content)).ToList();
        working.Add(new AiMessage("user", text));

        var toolContext = new AiToolContext(request.WorkspaceId, conversation.Id, request.UserId, conversation.Channel);
        var toolsUsed = new List<string>();
        var usage = AiUsage.Empty;
        var startedAt = Stopwatch.GetTimestamp();

        for (var iteration = 0; iteration < Math.Max(agent.MaxToolIterations, 1); iteration++)
        {
            var response = await provider.CompleteAsync(
                new AiRequest(agent.SystemPrompt, working, definitions, agent.Model, agent.Temperature),
                cancellationToken);
            if (response.IsFailure)
            {
                await repository.SaveChangesAsync(cancellationToken);
                return Result.Failure<AgentReplyDto>(response.Error);
            }

            var completion = response.Value;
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
                    DurationMs = Milliseconds(startedAt)
                }, cancellationToken);
                await repository.SaveChangesAsync(cancellationToken);
                return Result.Success(new AgentReplyDto(conversation.Id, reply, toolsUsed));
            }

            working.Add(new AiMessage("assistant", completion.Text ?? string.Empty, ToolCalls: completion.ToolCalls));
            foreach (var call in completion.ToolCalls)
            {
                var toolStartedAt = Stopwatch.GetTimestamp();
                var result = await tools.ExecuteAsync(call.Name, call.ArgumentsJson, enabledKeys, toolContext, cancellationToken);
                toolsUsed.Add(call.Name);
                await repository.AddToolExecutionAsync(new ToolExecution
                {
                    ConversationId = conversation.Id,
                    ToolKey = call.Name,
                    ArgumentsJson = Truncate(call.ArgumentsJson, MaxStoredToolResult),
                    ResultJson = result.IsSuccess ? Truncate(result.Value, MaxStoredToolResult) : null,
                    Status = result.IsSuccess ? "success" : "error",
                    ErrorCode = result.IsSuccess ? null : result.Error.Code,
                    DurationMs = Milliseconds(toolStartedAt)
                }, cancellationToken);
                working.Add(new AiMessage(
                    "tool",
                    result.IsSuccess ? result.Value : JsonSerializer.Serialize(new { error = result.Error.Code }, JsonOptions),
                    ToolCallId: call.Id,
                    ToolName: call.Name));
            }

            await repository.SaveChangesAsync(cancellationToken);
        }

        return Result.Failure<AgentReplyDto>(GelyxAiError.ToolLoopLimit);
    }

    private static long Milliseconds(long startedAt) => (long)Stopwatch.GetElapsedTime(startedAt).TotalMilliseconds;

    private static string Truncate(string value, int max) => value.Length <= max ? value : value[..max] + "…";
}
