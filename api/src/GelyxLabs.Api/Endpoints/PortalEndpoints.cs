namespace GelyxLabs.Api.Endpoints;

using GelyxLabs.Api.Authorization;
using GelyxLabs.Api.Common;
using GelyxLabs.Application.Abstractions.Dispatching;
using GelyxLabs.Application.Features.Portal;
using GelyxLabs.Domain.Errors;

public sealed class PortalEndpoints : IEndpointGroup
{
    public void MapEndpoints(IEndpointRouteBuilder app)
    {
        var group = app.MapGroup("portal").WithTags("Client portal");
        group.MapGet("me", GetMeAsync)
            .RequirePermission("client-portal.access")
            .RequirePermission("client-portal.read");
        group.MapPost("invite/{projectId:guid}", InviteAsync)
            .RequirePermission("client-projects.update");
    }

    private static async Task<IResult> GetMeAsync(IDispatcher dispatcher, CancellationToken cancellationToken)
    {
        var result = await dispatcher.Send(new GetPortalMeQuery(), cancellationToken);
        return result.IsSuccess ? Results.Ok(result.Value) : CreateProblemResult(result.Error);
    }

    private static async Task<IResult> InviteAsync(Guid projectId, IDispatcher dispatcher, CancellationToken cancellationToken)
    {
        var result = await dispatcher.Send(new InvitePortalUserCommand(projectId), cancellationToken);
        return result.IsSuccess ? Results.Ok(result.Value) : CreateProblemResult(result.Error);
    }

    private static IResult CreateProblemResult(Error error)
    {
        var statusCode = error.Code switch
        {
            "client_project_not_found" or "lead_not_found" => StatusCodes.Status404NotFound,
            "lead_email_required" => StatusCodes.Status422UnprocessableEntity,
            "unauthorized" => StatusCodes.Status401Unauthorized,
            _ => StatusCodes.Status400BadRequest
        };
        return Results.Problem(statusCode: statusCode, title: error.Description,
            extensions: new Dictionary<string, object?> { ["code"] = error.Code });
    }
}
