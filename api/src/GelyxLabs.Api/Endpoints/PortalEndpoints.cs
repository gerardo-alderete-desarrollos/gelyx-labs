namespace GelyxLabs.Api.Endpoints;

using GelyxLabs.Api.Authorization;
using GelyxLabs.Api.Common;
using GelyxLabs.Application.Abstractions.Dispatching;
using GelyxLabs.Application.Features.ClientProjects;
using GelyxLabs.Application.Features.Portal;
using GelyxLabs.Domain.Errors;
using Microsoft.AspNetCore.Mvc;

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
        group.MapGet("access/{projectId:guid}", GetAccessAsync)
            .RequirePermission("client-projects.read");
        group.MapPost("projects/{projectId:guid}/receipts", RegisterReceiptAsync)
            .RequirePermission("client-portal.access")
            .DisableAntiforgery();
        group.MapPost("projects/{projectId:guid}/milestones/{milestoneId:guid}/payment", CreatePaymentLinkAsync)
            .RequirePermission("client-portal.access");
    }

    private static async Task<IResult> GetMeAsync(IDispatcher dispatcher, CancellationToken cancellationToken)
    {
        var result = await dispatcher.Send(new GetPortalMeQuery(), cancellationToken);
        return result.IsSuccess ? Results.Ok(result.Value) : CreateProblemResult(result.Error);
    }

    private static async Task<IResult> GetAccessAsync(Guid projectId, IDispatcher dispatcher, CancellationToken cancellationToken)
    {
        var result = await dispatcher.Send(new GetPortalAccessQuery(projectId), cancellationToken);
        return result.IsSuccess ? Results.Ok(result.Value) : CreateProblemResult(result.Error);
    }

    private static async Task<IResult> InviteAsync(Guid projectId, IDispatcher dispatcher, CancellationToken cancellationToken)
    {
        var result = await dispatcher.Send(new InvitePortalUserCommand(projectId), cancellationToken);
        return result.IsSuccess ? Results.Ok(result.Value) : CreateProblemResult(result.Error);
    }

    private static async Task<IResult> CreatePaymentLinkAsync(Guid projectId, Guid milestoneId, IDispatcher dispatcher, CancellationToken cancellationToken)
    {
        var result = await dispatcher.Send(new CreatePortalMilestonePaymentCommand(projectId, milestoneId), cancellationToken);
        return result.IsSuccess ? Results.Ok(result.Value) : CreateProblemResult(result.Error);
    }

    private static async Task<IResult> RegisterReceiptAsync(
        Guid projectId,
        IFormFile? file,
        [FromForm] decimal amount,
        [FromForm] string? reference,
        [FromForm] string? link,
        [FromForm] Guid? milestoneId,
        IDispatcher dispatcher,
        CancellationToken cancellationToken)
    {
        byte[]? content = null;
        string? fileName = null;
        string? contentType = null;
        if (file is not null)
        {
            using var memory = new MemoryStream();
            await file.CopyToAsync(memory, cancellationToken);
            content = memory.ToArray();
            fileName = file.FileName;
            contentType = file.ContentType;
        }

        var result = await dispatcher.Send(new RegisterPortalReceiptCommand(
            projectId, milestoneId, amount, reference, link, fileName, contentType, content), cancellationToken);
        return result.IsSuccess ? Results.Created("/api/v1/portal/me", result.Value) : CreateProblemResult(result.Error);
    }

    private static IResult CreateProblemResult(Error error)
    {
        var statusCode = error.Code switch
        {
            "client_project_not_found" or "lead_not_found" or "final_quote_not_found" or "payment_milestone_not_found" => StatusCodes.Status404NotFound,
            "lead_email_required" or "final_quote_not_signed" or "invalid_amount" or "invalid_status" => StatusCodes.Status422UnprocessableEntity,
            "unauthorized" => StatusCodes.Status401Unauthorized,
            _ => StatusCodes.Status400BadRequest
        };
        return Results.Problem(statusCode: statusCode, title: error.Description,
            extensions: new Dictionary<string, object?> { ["code"] = error.Code });
    }
}
