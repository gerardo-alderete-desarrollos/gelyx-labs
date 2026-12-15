namespace GelyxLabs.Api.Endpoints;

using System.Text.Json;
using GelyxLabs.Api.Authorization;
using GelyxLabs.Api.Common;
using GelyxLabs.Application.Abstractions.Dispatching;
using GelyxLabs.Application.Abstractions.Security;
using GelyxLabs.Application.Features.Notifications;
using GelyxLabs.Domain.Errors;

public sealed class NotificationsEndpoints : IEndpointGroup
{
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);

    public void MapEndpoints(IEndpointRouteBuilder app)
    {
        var group = app.MapGroup("notifications").WithTags("Notifications");
        group.MapGet("", GetNotificationsAsync).RequirePermission("dashboard.access");
        group.MapGet("stream", StreamAsync).RequirePermission("dashboard.access");
        group.MapPost("read-all", MarkAllReadAsync).RequirePermission("dashboard.access");
        group.MapPost("{id:guid}/read", MarkReadAsync).RequirePermission("dashboard.access");
    }

    private static async Task<IResult> GetNotificationsAsync(int? limit, IDispatcher dispatcher, CancellationToken cancellationToken)
    {
        var result = await dispatcher.Send(new GetNotificationsQuery(limit ?? 50), cancellationToken);
        return Results.Ok(result.Value);
    }

    private static async Task<IResult> MarkReadAsync(Guid id, IDispatcher dispatcher, CancellationToken cancellationToken)
    {
        var result = await dispatcher.Send(new MarkNotificationReadCommand(id), cancellationToken);
        return result.IsSuccess ? Results.NoContent() : CreateProblemResult(result.Error);
    }

    private static async Task<IResult> MarkAllReadAsync(IDispatcher dispatcher, CancellationToken cancellationToken)
    {
        var result = await dispatcher.Send(new MarkAllNotificationsReadCommand(), cancellationToken);
        return Results.Ok(new { marked = result.Value });
    }

    private static async Task StreamAsync(
        HttpContext context,
        INotificationStream stream,
        IPermissionService permissionService,
        ICurrentUserService currentUser)
    {
        var cancellationToken = context.RequestAborted;
        if (currentUser.UserId is not { } userId)
        {
            context.Response.StatusCode = StatusCodes.Status401Unauthorized;
            return;
        }

        context.Response.ContentType = "text/event-stream";
        context.Response.Headers.CacheControl = "no-cache, no-transform";
        context.Response.Headers["X-Accel-Buffering"] = "no";

        var permissions = (await permissionService.GetPermissionsAsync(userId, cancellationToken))
            .ToHashSet(StringComparer.Ordinal);
        var subscription = stream.Subscribe(permissions);

        try
        {
            await WriteAsync(context, ": connected\n\n", cancellationToken);
            while (!cancellationToken.IsCancellationRequested)
            {
                using var timeout = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
                timeout.CancelAfter(TimeSpan.FromSeconds(20));
                try
                {
                    var notification = await subscription.Reader.ReadAsync(timeout.Token);
                    await WriteAsync(context, $"data: {JsonSerializer.Serialize(notification, JsonOptions)}\n\n", cancellationToken);
                }
                catch (OperationCanceledException) when (!cancellationToken.IsCancellationRequested)
                {
                    await WriteAsync(context, ": ping\n\n", cancellationToken);
                }
            }
        }
        catch (OperationCanceledException)
        {
            // The client closed the stream.
        }
        finally
        {
            stream.Unsubscribe(subscription.Id);
        }
    }

    private static async Task WriteAsync(HttpContext context, string content, CancellationToken cancellationToken)
    {
        await context.Response.WriteAsync(content, cancellationToken);
        await context.Response.Body.FlushAsync(cancellationToken);
    }

    private static IResult CreateProblemResult(Error error)
    {
        var statusCode = error.Code switch
        {
            "notification_not_found" => StatusCodes.Status404NotFound,
            _ => StatusCodes.Status400BadRequest
        };
        return Results.Problem(statusCode: statusCode, title: error.Description,
            extensions: new Dictionary<string, object?> { ["code"] = error.Code });
    }
}
