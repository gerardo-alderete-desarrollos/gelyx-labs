namespace GelyxLabs.Api.Endpoints;

using GelyxLabs.Api.Authorization;
using GelyxLabs.Api.Common;
using GelyxLabs.Application.Abstractions.Dispatching;
using GelyxLabs.Application.Features.ClientProjects;
using GelyxLabs.Domain.Errors;
using Microsoft.AspNetCore.Mvc;

public sealed class ClientProjectsEndpoints : IEndpointGroup
{
    public void MapEndpoints(IEndpointRouteBuilder app)
    {
        var group = app.MapGroup("client-projects").WithTags("Client projects");
        group.MapPost("", CreateAsync).RequirePermission("client-projects.create");
        group.MapGet("", GetAllAsync).RequirePermission("client-projects.read");
        group.MapGet("{id:guid}", GetByIdAsync).RequirePermission("client-projects.read");
        group.MapPut("{id:guid}/status", UpdateStatusAsync).RequirePermission("client-projects.update");
        group.MapPut("{id:guid}/intake/review", ReviewIntakeAsync).RequirePermission("client-projects.update");
        group.MapPut("intake-items/{itemId:guid}", UpdateItemAsync).RequirePermission("client-projects.update");

        var publicGroup = app.MapGroup("public/intake").WithTags("Public intake");
        publicGroup.MapGet("{token}", GetPublicAsync).AllowAnonymous();
        publicGroup.MapPut("{token}/items/{itemId:guid}", SaveItemAsync).AllowAnonymous();
        publicGroup.MapPost("{token}/submit", SubmitAsync).AllowAnonymous();
    }

    private static async Task<IResult> CreateAsync([FromBody] CreateClientProjectRequest request, IDispatcher dispatcher, CancellationToken cancellationToken)
    {
        var result = await dispatcher.Send(new CreateClientProjectCommand(request.LeadId), cancellationToken);
        return result.IsSuccess ? Results.Created($"/api/v1/client-projects/{result.Value!.Id}", result.Value) : CreateProblemResult(result.Error);
    }

    private static async Task<IResult> GetAllAsync(IDispatcher dispatcher, CancellationToken cancellationToken)
    {
        var result = await dispatcher.Send(new GetClientProjectsQuery(), cancellationToken);
        return Results.Ok(result.Value);
    }

    private static async Task<IResult> GetByIdAsync(Guid id, IDispatcher dispatcher, CancellationToken cancellationToken)
    {
        var result = await dispatcher.Send(new GetClientProjectQuery(id), cancellationToken);
        return result.IsSuccess ? Results.Ok(result.Value) : CreateProblemResult(result.Error);
    }

    private static async Task<IResult> UpdateStatusAsync(Guid id, [FromBody] UpdateClientProjectStatusRequest request, IDispatcher dispatcher, CancellationToken cancellationToken)
    {
        var result = await dispatcher.Send(new UpdateClientProjectStatusCommand(id, request.Status), cancellationToken);
        return result.IsSuccess ? Results.Ok(result.Value) : CreateProblemResult(result.Error);
    }

    private static async Task<IResult> ReviewIntakeAsync(Guid id, [FromBody] ReviewIntakeRequest request, IDispatcher dispatcher, CancellationToken cancellationToken)
    {
        var result = await dispatcher.Send(new ReviewIntakeCommand(id, request.Approve), cancellationToken);
        return result.IsSuccess ? Results.Ok(result.Value) : CreateProblemResult(result.Error);
    }

    private static async Task<IResult> UpdateItemAsync(Guid itemId, [FromBody] UpdateIntakeItemRequest request, IDispatcher dispatcher, CancellationToken cancellationToken)
    {
        var result = await dispatcher.Send(new UpdateIntakeItemCommand(itemId, request.Status), cancellationToken);
        return result.IsSuccess ? Results.Ok(result.Value) : CreateProblemResult(result.Error);
    }

    private static async Task<IResult> GetPublicAsync(string token, IDispatcher dispatcher, CancellationToken cancellationToken)
    {
        var result = await dispatcher.Send(new GetIntakeByTokenQuery(token), cancellationToken);
        return result.IsSuccess ? Results.Ok(result.Value) : CreateProblemResult(result.Error);
    }

    private static async Task<IResult> SaveItemAsync(string token, Guid itemId, [FromBody] SaveIntakeItemRequest request, IDispatcher dispatcher, CancellationToken cancellationToken)
    {
        var result = await dispatcher.Send(new SaveIntakeItemCommand(token, itemId, request.Value), cancellationToken);
        return result.IsSuccess ? Results.Ok(result.Value) : CreateProblemResult(result.Error);
    }

    private static async Task<IResult> SubmitAsync(string token, IDispatcher dispatcher, CancellationToken cancellationToken)
    {
        var result = await dispatcher.Send(new SubmitIntakeCommand(token), cancellationToken);
        return result.IsSuccess ? Results.Ok(result.Value) : CreateProblemResult(result.Error);
    }

    private static IResult CreateProblemResult(Error error)
    {
        var statusCode = error.Code switch
        {
            "client_project_not_found" or "intake_not_found" or "intake_item_not_found" or "lead_not_found" => StatusCodes.Status404NotFound,
            "intake_closed" or "intake_required_pending" => StatusCodes.Status409Conflict,
            _ => StatusCodes.Status400BadRequest
        };
        return Results.Problem(statusCode: statusCode, title: error.Description,
            extensions: new Dictionary<string, object?> { ["code"] = error.Code });
    }
}

public sealed record CreateClientProjectRequest(Guid LeadId);
public sealed record UpdateClientProjectStatusRequest(string Status);
public sealed record ReviewIntakeRequest(bool Approve);
public sealed record UpdateIntakeItemRequest(string Status);
public sealed record SaveIntakeItemRequest(string? Value);
