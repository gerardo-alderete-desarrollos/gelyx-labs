namespace GelyxLabs.Api.Endpoints;

using GelyxLabs.Api.Authorization;
using GelyxLabs.Api.Common;
using GelyxLabs.Application.Abstractions.Dispatching;
using GelyxLabs.Application.Features.GelyxAi;
using GelyxLabs.Api.Services.Messaging;
using Microsoft.Extensions.Options;
using GelyxLabs.Domain.Errors;
using System.Text.Json;
using Microsoft.AspNetCore.Mvc;

public sealed class GelyxAiEndpoints : IEndpointGroup
{
    public void MapEndpoints(IEndpointRouteBuilder app)
    {
        var group = app.MapGroup("gelyx-ai").WithTags("Gelyx AI");

        group.MapGet("agents", GetAgentsAsync).RequirePermission("gelyx-ai.access").RequirePermission("gelyx-ai.read");
        group.MapPut("agents/{key}", UpdateAgentAsync).RequirePermission("gelyx-ai.access").RequirePermission("gelyx-ai.manage");

        group.MapPost("chat", ChatAsync).RequirePermission("gelyx-ai.access").RequirePermission("gelyx-ai.use").RequireRateLimiting("ai-chat");
        group.MapGet("conversations", GetConversationsAsync).RequirePermission("gelyx-ai.access").RequirePermission("gelyx-ai.read");
        group.MapGet("conversations/{id:guid}", GetConversationAsync).RequirePermission("gelyx-ai.access").RequirePermission("gelyx-ai.read");

        group.MapGet("knowledge", GetKnowledgeAsync).RequirePermission("gelyx-ai.access").RequirePermission("gelyx-ai.read");
        group.MapPost("knowledge", CreateKnowledgeAsync).RequirePermission("gelyx-ai.access").RequirePermission("gelyx-ai.manage");
        group.MapPost("knowledge/{id:guid}/archive", ArchiveKnowledgeAsync).RequirePermission("gelyx-ai.access").RequirePermission("gelyx-ai.manage");

        group.MapGet("channels", GetChannelsAsync).RequirePermission("gelyx-ai.access").RequirePermission("gelyx-ai.read");
        group.MapGet("metrics", GetMetricsAsync).RequirePermission("gelyx-ai.access").RequirePermission("gelyx-ai.read");
        group.MapGet("follow-ups", GetFollowUpsAsync).RequirePermission("gelyx-ai.access").RequirePermission("gelyx-ai.read");
        group.MapPost("follow-ups", CreateFollowUpAsync).RequirePermission("gelyx-ai.access").RequirePermission("gelyx-ai.use");
        group.MapPut("follow-ups/{id:guid}/complete", CompleteFollowUpAsync).RequirePermission("gelyx-ai.access").RequirePermission("gelyx-ai.use");

        var publicGroup = app.MapGroup("public/gelyx-ai").WithTags("Gelyx AI public");
        publicGroup.MapPost("chat", PublicChatAsync).AllowAnonymous().RequireRateLimiting("ai-chat");
        publicGroup.MapGet("chat/{token}", GetPublicChatHistoryAsync).AllowAnonymous().RequireRateLimiting("ai-chat");
        publicGroup.MapGet("whatsapp/webhook", VerifyWhatsAppWebhook).AllowAnonymous();
        publicGroup.MapPost("whatsapp/webhook", ReceiveWhatsAppWebhookAsync).AllowAnonymous();
    }

    private static IResult VerifyWhatsAppWebhook(HttpContext context, IOptions<WhatsAppOptions> options)
    {
        var mode = context.Request.Query["hub.mode"].ToString();
        var token = context.Request.Query["hub.verify_token"].ToString();
        var challenge = context.Request.Query["hub.challenge"].ToString();
        return mode == "subscribe" && !string.IsNullOrEmpty(options.Value.VerifyToken) && token == options.Value.VerifyToken
            ? Results.Text(challenge, "text/plain")
            : Results.Unauthorized();
    }

    private static async Task<IResult> ReceiveWhatsAppWebhookAsync(HttpContext context, IOptions<WhatsAppOptions> options, IDispatcher dispatcher, CancellationToken cancellationToken)
    {
        using var reader = new StreamReader(context.Request.Body);
        var payload = await reader.ReadToEndAsync(cancellationToken);
        if (!WhatsAppSignature.IsValid(options.Value.AppSecret, payload, context.Request.Headers["X-Hub-Signature-256"].FirstOrDefault()))
            return Results.Unauthorized();
        var result = await dispatcher.Send(new ReceiveWhatsAppWebhookCommand(payload), cancellationToken);
        return result.IsSuccess ? Results.Ok(new { queued = result.Value }) : CreateProblemResult(result.Error);
    }

    private static async Task<IResult> GetMetricsAsync([FromQuery] int? days, IDispatcher dispatcher, CancellationToken cancellationToken)
    {
        var result = await dispatcher.Send(new GetAiMetricsQuery(days is > 0 ? days.Value : 14), cancellationToken);
        return Results.Ok(result.Value);
    }

    private static async Task<IResult> GetFollowUpsAsync([FromQuery] string? status, IDispatcher dispatcher, CancellationToken cancellationToken)
    {
        var result = await dispatcher.Send(new GetFollowUpTasksQuery(status ?? "open"), cancellationToken);
        return Results.Ok(result.Value);
    }

    private static async Task<IResult> CreateFollowUpAsync([FromBody] CreateFollowUpRequest request, IDispatcher dispatcher, CancellationToken cancellationToken)
    {
        var result = await dispatcher.Send(new CreateFollowUpTaskCommand(request.Title, request.Notes, request.LeadId, request.DueAt), cancellationToken);
        return result.IsSuccess ? Results.Created($"/api/v1/gelyx-ai/follow-ups/{result.Value!.Id}", result.Value) : CreateProblemResult(result.Error);
    }

    private static async Task<IResult> CompleteFollowUpAsync(Guid id, IDispatcher dispatcher, CancellationToken cancellationToken)
    {
        var result = await dispatcher.Send(new CompleteFollowUpTaskCommand(id), cancellationToken);
        return result.IsSuccess ? Results.Ok(result.Value) : CreateProblemResult(result.Error);
    }

    private static async Task<IResult> GetChannelsAsync(IDispatcher dispatcher, CancellationToken cancellationToken)
    {
        var result = await dispatcher.Send(new GetChannelsQuery(), cancellationToken);
        return Results.Ok(result.Value);
    }

    private static async Task<IResult> GetPublicChatHistoryAsync(string token, IDispatcher dispatcher, CancellationToken cancellationToken)
    {
        var result = await dispatcher.Send(new GetPublicChatHistoryQuery(token), cancellationToken);
        return result.IsSuccess ? Results.Ok(result.Value) : CreateProblemResult(result.Error);
    }

    private static readonly JsonSerializerOptions SseJsonOptions = new(JsonSerializerDefaults.Web);

    private static async Task PublicChatAsync([FromBody] PublicChatRequest request, IDispatcher dispatcher, HttpContext context, CancellationToken cancellationToken)
    {
        var result = await dispatcher.Send(new StartPublicChatCommand(request.Token, request.Message, request.Language), cancellationToken);
        if (result.IsFailure)
        {
            context.Response.StatusCode = StatusCodeFor(result.Error);
            await context.Response.WriteAsJsonAsync(new
            {
                title = result.Error.Description,
                status = context.Response.StatusCode,
                code = result.Error.Code
            }, cancellationToken);
            return;
        }

        var chat = result.Value;
        context.Response.ContentType = "text/event-stream";
        context.Response.Headers.CacheControl = "no-cache, no-transform";
        context.Response.Headers["X-Accel-Buffering"] = "no";
        await WriteEventAsync(context, "conversation", new { token = chat.Token }, cancellationToken);
        await foreach (var streamEvent in chat.Events)
        {
            switch (streamEvent)
            {
                case AgentStreamEvent.Delta delta:
                    await WriteEventAsync(context, "delta", new { text = delta.Text }, cancellationToken);
                    break;
                case AgentStreamEvent.Completed completed:
                    await WriteEventAsync(context, "done", new { reply = completed.Reply.Reply, toolsUsed = completed.Reply.ToolsUsed }, cancellationToken);
                    break;
                case AgentStreamEvent.Failed failed:
                    await WriteEventAsync(context, "error", new { code = failed.Error.Code }, cancellationToken);
                    break;
            }
        }
    }

    private static async Task WriteEventAsync(HttpContext context, string eventName, object data, CancellationToken cancellationToken)
    {
        await context.Response.WriteAsync($"event: {eventName}\ndata: {JsonSerializer.Serialize(data, SseJsonOptions)}\n\n", cancellationToken);
        await context.Response.Body.FlushAsync(cancellationToken);
    }

    private static async Task<IResult> GetAgentsAsync(IDispatcher dispatcher, CancellationToken cancellationToken)
    {
        var result = await dispatcher.Send(new GetAgentsQuery(), cancellationToken);
        return Results.Ok(result.Value);
    }

    private static async Task<IResult> UpdateAgentAsync(string key, [FromBody] UpdateAgentRequest request, IDispatcher dispatcher, CancellationToken cancellationToken)
    {
        var result = await dispatcher.Send(new UpdateAgentCommand(key, request.SystemPrompt, request.Model, request.Temperature, request.MaxToolIterations, request.Tools), cancellationToken);
        return result.IsSuccess ? Results.Ok(result.Value) : CreateProblemResult(result.Error);
    }

    private static async Task<IResult> ChatAsync([FromBody] ChatRequest request, IDispatcher dispatcher, CancellationToken cancellationToken)
    {
        var result = await dispatcher.Send(new SendChatMessageCommand(request.AgentKey, request.ConversationId, request.Message, request.AllowWriteActions, request.ConfirmedExecutionIds), cancellationToken);
        return result.IsSuccess ? Results.Ok(result.Value) : CreateProblemResult(result.Error);
    }

    private static async Task<IResult> GetConversationsAsync([FromQuery] int? page, [FromQuery] int? pageSize, IDispatcher dispatcher, CancellationToken cancellationToken)
    {
        // Nullable on purpose: minimal APIs reject missing non-nullable query values with a 400.
        var result = await dispatcher.Send(new GetConversationsQuery(page is > 0 ? page.Value : 1, pageSize is > 0 ? pageSize.Value : 20), cancellationToken);
        return Results.Ok(result.Value);
    }

    private static async Task<IResult> GetConversationAsync(Guid id, IDispatcher dispatcher, CancellationToken cancellationToken)
    {
        var result = await dispatcher.Send(new GetConversationQuery(id), cancellationToken);
        return result.IsSuccess ? Results.Ok(result.Value) : CreateProblemResult(result.Error);
    }

    private static async Task<IResult> GetKnowledgeAsync(IDispatcher dispatcher, CancellationToken cancellationToken)
    {
        var result = await dispatcher.Send(new GetKnowledgeQuery(), cancellationToken);
        return Results.Ok(result.Value);
    }

    private static async Task<IResult> CreateKnowledgeAsync([FromBody] CreateKnowledgeRequest request, IDispatcher dispatcher, CancellationToken cancellationToken)
    {
        var result = await dispatcher.Send(new CreateKnowledgeCommand(request.Title, request.Content), cancellationToken);
        return result.IsSuccess ? Results.Created($"/api/v1/gelyx-ai/knowledge/{result.Value!.Id}", result.Value) : CreateProblemResult(result.Error);
    }

    private static async Task<IResult> ArchiveKnowledgeAsync(Guid id, IDispatcher dispatcher, CancellationToken cancellationToken)
    {
        var result = await dispatcher.Send(new ArchiveKnowledgeCommand(id), cancellationToken);
        return result.IsSuccess ? Results.Ok(result.Value) : CreateProblemResult(result.Error);
    }

    private static IResult CreateProblemResult(Error error) =>
        Results.Problem(
            statusCode: StatusCodeFor(error),
            title: error.Description,
            extensions: new Dictionary<string, object?> { ["code"] = error.Code });

    private static int StatusCodeFor(Error error)
    {
        return error.Code switch
        {
            "gelyx_ai_agent_not_found" or "gelyx_ai_conversation_not_found" or "gelyx_ai_knowledge_not_found" or "follow_up_task_not_found" or "lead_not_found" => StatusCodes.Status404NotFound,
            "gelyx_ai_empty_message" or "gelyx_ai_knowledge_empty" => StatusCodes.Status422UnprocessableEntity,
            "gelyx_ai_tool_not_allowed" or "gelyx_ai_tool_loop_limit" or "human_confirmation_required" => StatusCodes.Status409Conflict,
            "forbidden" => StatusCodes.Status403Forbidden,
            "ai_provider_not_configured" => StatusCodes.Status503ServiceUnavailable,
            "ai_provider_rate_limited" => StatusCodes.Status429TooManyRequests,
            "ai_provider_request_failed" or "ai_provider_invalid_response" => StatusCodes.Status502BadGateway,
            _ => StatusCodes.Status400BadRequest
        };
    }
}

public sealed record UpdateAgentRequest(string SystemPrompt, string? Model, decimal? Temperature, int MaxToolIterations, IReadOnlyList<string>? Tools = null);
public sealed record ChatRequest(string AgentKey, Guid? ConversationId, string Message, bool AllowWriteActions = false, IReadOnlyList<Guid>? ConfirmedExecutionIds = null);
public sealed record CreateKnowledgeRequest(string Title, string Content);
public sealed record PublicChatRequest(string? Token, string Message, string? Language = null);
public sealed record CreateFollowUpRequest(string Title, string? Notes, Guid? LeadId, DateTimeOffset? DueAt);

