namespace GelyxLabs.Api.Endpoints;

using GelyxLabs.Api.Authorization;
using GelyxLabs.Api.Common;
using GelyxLabs.Application.Abstractions.Dispatching;
using GelyxLabs.Application.Features.Leads;
using GelyxLabs.Domain.Errors;
using Microsoft.AspNetCore.Mvc;

public sealed class LeadsEndpoints : IEndpointGroup
{
    public void MapEndpoints(IEndpointRouteBuilder app)
    {
        var group = app.MapGroup("leads").WithTags("Leads");
        group.MapPost("", CreateAsync).AllowAnonymous().RequireRateLimiting("public");
        group.MapGet("", GetAllAsync).RequirePermission("leads.read");
        group.MapGet("export", ExportAsync).RequirePermission("leads.read");
        group.MapGet("{id:guid}", GetByIdAsync).RequirePermission("leads.read");
        group.MapPut("{id:guid}", UpdateAsync).RequirePermission("leads.update");
        group.MapDelete("{id:guid}", DeleteAsync).RequirePermission("leads.delete");
        group.MapPost("{id:guid}/respond", RespondAsync).RequirePermission("leads.respond");
        group.MapPost("{id:guid}/resend", ResendAsync).RequirePermission("leads.respond");
        group.MapGet("{id:guid}/quote-template", GetQuoteTemplateAsync).RequirePermission("leads.read");
        group.MapGet("{id:guid}/response-template", GetResponseTemplateAsync).RequirePermission("leads.read");
        group.MapPost("{id:guid}/booking-link", SendBookingLinkAsync).RequirePermission("leads.respond");
        group.MapGet("{id:guid}/activities", GetActivitiesAsync).RequirePermission("leads.read");
    }

    private static async Task<IResult> CreateAsync([FromBody] CreateLeadRequest request, IDispatcher dispatcher, CancellationToken cancellationToken)
    {
        var command = new CreateLeadCommand(request.Name, request.Email, request.Phone, request.Company, request.Service, request.Budget, request.Message,
            request.ProjectType, request.Timeline, request.PreferredContact, request.MeetingRequested, request.Source, request.Quote, request.PrivacyAccepted);
        var result = await dispatcher.Send(command, cancellationToken);
        return result.IsSuccess ? Results.Created($"/api/v1/leads/{result.Value!.Id}", result.Value) : CreateProblemResult(result.Error);
    }

    private static async Task<IResult> GetAllAsync(IDispatcher dispatcher, [FromQuery] string? status, [FromQuery] string? search,
        [FromQuery] int page, [FromQuery] int pageSize, CancellationToken cancellationToken)
    {
        var result = await dispatcher.Send(new GetLeadsQuery(status, search, page <= 0 ? 1 : page, pageSize <= 0 ? 10 : pageSize), cancellationToken);
        return Results.Ok(result.Value);
    }

    private static async Task<IResult> ExportAsync(IDispatcher dispatcher, CancellationToken cancellationToken)
    {
        var result = await dispatcher.Send(new ExportLeadsQuery(), cancellationToken);
        return Results.File(System.Text.Encoding.UTF8.GetBytes(result.Value!), "text/csv", "leads.csv");
    }

    private static async Task<IResult> GetByIdAsync(Guid id, IDispatcher dispatcher, CancellationToken cancellationToken)
    {
        var result = await dispatcher.Send(new GetLeadByIdQuery(id), cancellationToken);
        return result.IsSuccess ? Results.Ok(result.Value) : CreateProblemResult(result.Error);
    }

    private static async Task<IResult> UpdateAsync(Guid id, [FromBody] UpdateLeadRequest request, IDispatcher dispatcher, CancellationToken cancellationToken)
    {
        var command = new UpdateLeadCommand(id, request.Status, request.Notes, request.MeetingStatus, request.MeetingAt);
        var result = await dispatcher.Send(command, cancellationToken);
        return result.IsSuccess ? Results.Ok(result.Value) : CreateProblemResult(result.Error);
    }

    private static async Task<IResult> DeleteAsync(Guid id, IDispatcher dispatcher, CancellationToken cancellationToken)
    {
        var result = await dispatcher.Send(new DeleteLeadCommand(id), cancellationToken);
        return result.IsSuccess ? Results.NoContent() : CreateProblemResult(result.Error);
    }

    private static async Task<IResult> RespondAsync(Guid id, [FromBody] RespondLeadRequest request, IDispatcher dispatcher, CancellationToken cancellationToken)
    {
        var command = new RespondLeadCommand(id, request.Channel, request.Subject, request.Body);
        var result = await dispatcher.Send(command, cancellationToken);
        return result.IsSuccess ? Results.Ok(result.Value) : CreateProblemResult(result.Error);
    }

    private static async Task<IResult> GetQuoteTemplateAsync(Guid id, IDispatcher dispatcher, CancellationToken cancellationToken)
    {
        var result = await dispatcher.Send(new GetQuoteTemplateQuery(id), cancellationToken);
        return result.IsSuccess ? Results.Ok(result.Value) : CreateProblemResult(result.Error);
    }

    private static async Task<IResult> GetResponseTemplateAsync(Guid id, IDispatcher dispatcher, CancellationToken cancellationToken)
    {
        var result = await dispatcher.Send(new GetLeadResponseTemplateQuery(id), cancellationToken);
        return result.IsSuccess ? Results.Ok(result.Value) : CreateProblemResult(result.Error);
    }

    private static async Task<IResult> SendBookingLinkAsync(Guid id, IDispatcher dispatcher, CancellationToken cancellationToken)
    {
        var result = await dispatcher.Send(new SendLeadBookingLinkCommand(id), cancellationToken);
        return result.IsSuccess ? Results.Ok(result.Value) : CreateProblemResult(result.Error);
    }

    private static async Task<IResult> ResendAsync(Guid id, [FromBody] ResendLeadRequest request, IDispatcher dispatcher, CancellationToken cancellationToken)
    {
        var result = await dispatcher.Send(new ResendLeadQuoteCommand(id, request.Channel), cancellationToken);
        return result.IsSuccess ? Results.Ok(result.Value) : CreateProblemResult(result.Error);
    }

    private static async Task<IResult> GetActivitiesAsync(Guid id, IDispatcher dispatcher, CancellationToken cancellationToken)
    {
        var result = await dispatcher.Send(new GetLeadActivitiesQuery(id), cancellationToken);
        return result.IsSuccess ? Results.Ok(result.Value) : CreateProblemResult(result.Error);
    }

    private static IResult CreateProblemResult(Error error)
    {
        var statusCode = error.Code switch
        {
            "lead_not_found" => StatusCodes.Status404NotFound,
            "lead_already_responded" or "lead_not_responded" => StatusCodes.Status409Conflict,
            "lead_without_quote" or "lead_booking_unavailable" => StatusCodes.Status422UnprocessableEntity,
            "lead_delivery_failed" => StatusCodes.Status502BadGateway,
            _ => StatusCodes.Status400BadRequest
        };
        return Results.Problem(statusCode: statusCode, title: error.Description,
            extensions: new Dictionary<string, object?> { ["code"] = error.Code });
    }
}

public sealed record CreateLeadRequest(
    string Name, string Email, string? Phone, string? Company, string? Service, string? Budget, string Message,
    string? ProjectType = null, string? Timeline = null, string? PreferredContact = null, bool MeetingRequested = false, string? Source = null,
    LeadQuoteDto? Quote = null, bool PrivacyAccepted = false);
public sealed record UpdateLeadRequest(string Status, string? Notes, string? MeetingStatus = null, DateTimeOffset? MeetingAt = null);
public sealed record RespondLeadRequest(string Channel, string? Subject, string? Body);
public sealed record ResendLeadRequest(string Channel);
