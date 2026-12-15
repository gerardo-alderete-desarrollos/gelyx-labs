namespace GelyxLabs.Api.Endpoints;

using GelyxLabs.Api.Authorization;
using GelyxLabs.Api.Common;
using GelyxLabs.Application.Abstractions.Dispatching;
using GelyxLabs.Application.Features.Meetings;
using GelyxLabs.Domain.Errors;
using Microsoft.AspNetCore.Mvc;

public sealed class MeetingsEndpoints : IEndpointGroup
{
    public void MapEndpoints(IEndpointRouteBuilder app)
    {
        var group = app.MapGroup("meetings").WithTags("Meetings");
        group.MapPost("invitations", CreateInvitationAsync).RequirePermission("meetings.create");
        group.MapPost("invitations/send", SendInvitationAsync).RequirePermission("meetings.create");
        group.MapGet("eligibility", GetEligibilityAsync).RequirePermission("meetings.read");
        group.MapGet("", GetMeetingsAsync).RequirePermission("meetings.read");
        group.MapPut("{id:guid}/cancel", CancelAsync).RequirePermission("meetings.update");
        group.MapPut("{id:guid}/reschedule", RescheduleAsync).RequirePermission("meetings.update");
        group.MapGet("{id:guid}/availability", GetAvailabilityAsync).RequirePermission("meetings.read");
        group.MapGet("holidays", GetHolidaysAsync).RequirePermission("meetings.read");
        group.MapPost("holidays", CreateHolidayAsync).RequirePermission("meetings.create");
        group.MapDelete("holidays/{id:guid}", DeleteHolidayAsync).RequirePermission("meetings.delete");
        group.MapGet("advisors", GetAdvisorsAsync).RequirePermission("meetings.read");
        group.MapPost("advisors", CreateAdvisorAsync).RequirePermission("meetings.create");
        group.MapDelete("advisors/{id:guid}", DeleteAdvisorAsync).RequirePermission("meetings.delete");
        group.MapGet("types", GetTypesAsync).RequirePermission("meetings.read");
        group.MapGet("export", ExportAsync).RequirePermission("meetings.read");

        var publicGroup = app.MapGroup("public/meetings").WithTags("Public Meetings");
        publicGroup.MapGet("{token}", GetPublicAsync).AllowAnonymous();
        publicGroup.MapPost("{token}/book", BookAsync).AllowAnonymous().RequireRateLimiting("public");
        publicGroup.MapGet("booking/{token}", GetPublicMeetingAsync).AllowAnonymous();
        publicGroup.MapPost("booking/{token}/cancel", CancelPublicAsync).AllowAnonymous().RequireRateLimiting("public");
        publicGroup.MapPost("booking/{token}/reschedule", ReschedulePublicAsync).AllowAnonymous().RequireRateLimiting("public");
    }

    private static async Task<IResult> CreateInvitationAsync([FromBody] CreateInvitationRequest request, IDispatcher dispatcher, CancellationToken cancellationToken)
    {
        var result = await dispatcher.Send(new CreateMeetingInvitationCommand(request.LeadId, request.MeetingTypeKey), cancellationToken);
        return result.IsSuccess ? Results.Created($"/api/v1/meetings/invitations/{result.Value!.Id}", result.Value) : CreateProblemResult(result.Error);
    }

    private static async Task<IResult> SendInvitationAsync([FromBody] CreateInvitationRequest request, IDispatcher dispatcher, CancellationToken cancellationToken)
    {
        var result = await dispatcher.Send(new SendMeetingInvitationCommand(request.LeadId, request.MeetingTypeKey), cancellationToken);
        return result.IsSuccess ? Results.Ok(result.Value) : CreateProblemResult(result.Error);
    }

    private static async Task<IResult> GetEligibilityAsync(IDispatcher dispatcher, [FromQuery] Guid leadId, CancellationToken cancellationToken)
    {
        var result = await dispatcher.Send(new GetMeetingEligibilityQuery(leadId), cancellationToken);
        return result.IsSuccess ? Results.Ok(result.Value) : CreateProblemResult(result.Error);
    }

    private static async Task<IResult> GetMeetingsAsync(IDispatcher dispatcher, CancellationToken cancellationToken)
    {
        var result = await dispatcher.Send(new GetMeetingsQuery(), cancellationToken);
        return Results.Ok(result.Value);
    }

    private static async Task<IResult> CancelAsync(Guid id, IDispatcher dispatcher, CancellationToken cancellationToken)
    {
        var result = await dispatcher.Send(new CancelMeetingCommand(id), cancellationToken);
        return result.IsSuccess ? Results.Ok(result.Value) : CreateProblemResult(result.Error);
    }

    private static async Task<IResult> RescheduleAsync(Guid id, [FromBody] RescheduleMeetingRequest request, IDispatcher dispatcher, CancellationToken cancellationToken)
    {
        var result = await dispatcher.Send(new RescheduleMeetingCommand(id, request.StartsAt), cancellationToken);
        return result.IsSuccess ? Results.Ok(result.Value) : CreateProblemResult(result.Error);
    }

    private static async Task<IResult> GetAvailabilityAsync(Guid id, IDispatcher dispatcher, CancellationToken cancellationToken)
    {
        var result = await dispatcher.Send(new GetMeetingAvailabilityQuery(id), cancellationToken);
        return result.IsSuccess ? Results.Ok(result.Value) : CreateProblemResult(result.Error);
    }

    private static async Task<IResult> GetHolidaysAsync(IDispatcher dispatcher, [FromQuery] int? year, CancellationToken cancellationToken)
    {
        var result = await dispatcher.Send(new GetHolidaysQuery(year), cancellationToken);
        return Results.Ok(result.Value);
    }

    private static async Task<IResult> CreateHolidayAsync([FromBody] CreateHolidayRequest request, IDispatcher dispatcher, CancellationToken cancellationToken)
    {
        var result = await dispatcher.Send(new CreateHolidayCommand(request.Date, request.Name, request.IsBridge), cancellationToken);
        return result.IsSuccess ? Results.Created("/api/v1/meetings/holidays", result.Value) : CreateProblemResult(result.Error);
    }

    private static async Task<IResult> DeleteHolidayAsync(Guid id, IDispatcher dispatcher, CancellationToken cancellationToken)
    {
        var result = await dispatcher.Send(new DeleteHolidayCommand(id), cancellationToken);
        return result.IsSuccess ? Results.NoContent() : CreateProblemResult(result.Error);
    }

    private static async Task<IResult> GetAdvisorsAsync(IDispatcher dispatcher, CancellationToken cancellationToken)
    {
        var result = await dispatcher.Send(new GetAdvisorsQuery(), cancellationToken);
        return Results.Ok(result.Value);
    }

    private static async Task<IResult> CreateAdvisorAsync([FromBody] CreateAdvisorRequest request, IDispatcher dispatcher, CancellationToken cancellationToken)
    {
        var result = await dispatcher.Send(new CreateAdvisorCommand(request.Name, request.Email, request.CalendarId, request.UserEmail), cancellationToken);
        return result.IsSuccess ? Results.Created("/api/v1/meetings/advisors", result.Value) : CreateProblemResult(result.Error);
    }

    private static async Task<IResult> DeleteAdvisorAsync(Guid id, IDispatcher dispatcher, CancellationToken cancellationToken)
    {
        var result = await dispatcher.Send(new DeleteAdvisorCommand(id), cancellationToken);
        return result.IsSuccess ? Results.NoContent() : CreateProblemResult(result.Error);
    }

    private static async Task<IResult> ExportAsync(IDispatcher dispatcher, CancellationToken cancellationToken)
    {
        var result = await dispatcher.Send(new ExportMeetingsQuery(), cancellationToken);
        return Results.File(System.Text.Encoding.UTF8.GetBytes(result.Value!), "text/csv", "reuniones.csv");
    }

    private static async Task<IResult> GetTypesAsync(IDispatcher dispatcher, CancellationToken cancellationToken)
    {
        var result = await dispatcher.Send(new GetMeetingTypesQuery(), cancellationToken);
        return Results.Ok(result.Value);
    }

    private static async Task<IResult> GetPublicAsync(string token, IDispatcher dispatcher, CancellationToken cancellationToken)
    {
        var result = await dispatcher.Send(new GetPublicInvitationQuery(token), cancellationToken);
        return result.IsSuccess ? Results.Ok(result.Value) : CreateProblemResult(result.Error);
    }

    private static async Task<IResult> BookAsync(string token, [FromBody] BookMeetingRequest request, IDispatcher dispatcher, CancellationToken cancellationToken)
    {
        var result = await dispatcher.Send(new BookMeetingCommand(token, request.Name, request.Email, request.Phone, request.StartsAt, request.Extend, request.PrivacyAccepted), cancellationToken);
        return result.IsSuccess ? Results.Created($"/api/v1/meetings/{result.Value!.Id}", result.Value) : CreateProblemResult(result.Error);
    }

    private static async Task<IResult> GetPublicMeetingAsync(string token, IDispatcher dispatcher, CancellationToken cancellationToken)
    {
        var result = await dispatcher.Send(new GetPublicMeetingQuery(token), cancellationToken);
        return result.IsSuccess ? Results.Ok(result.Value) : CreateProblemResult(result.Error);
    }

    private static async Task<IResult> CancelPublicAsync(string token, IDispatcher dispatcher, CancellationToken cancellationToken)
    {
        var result = await dispatcher.Send(new CancelPublicMeetingCommand(token), cancellationToken);
        return result.IsSuccess ? Results.Ok(result.Value) : CreateProblemResult(result.Error);
    }

    private static async Task<IResult> ReschedulePublicAsync(string token, [FromBody] RescheduleMeetingRequest request, IDispatcher dispatcher, CancellationToken cancellationToken)
    {
        var result = await dispatcher.Send(new ReschedulePublicMeetingCommand(token, request.StartsAt), cancellationToken);
        return result.IsSuccess ? Results.Ok(result.Value) : CreateProblemResult(result.Error);
    }

    private static IResult CreateProblemResult(Error error)
    {
        var statusCode = error.Code switch
        {
            "meeting_invitation_not_found" or "meeting_type_not_found" or "meeting_not_found" or "lead_not_found" or "holiday_not_found" or "advisor_not_found" or "advisor_user_not_found" => StatusCodes.Status404NotFound,
            "meeting_invitation_used" or "meeting_slot_unavailable" or "holiday_duplicate" or "meeting_change_too_late" or "meeting_cancelled" or "meeting_type_not_allowed" or "advisor_user_already_linked" => StatusCodes.Status409Conflict,
            "meeting_invitation_expired" => StatusCodes.Status410Gone,
            "support_plan_required" => StatusCodes.Status422UnprocessableEntity,
            _ => StatusCodes.Status400BadRequest
        };
        return Results.Problem(statusCode: statusCode, title: error.Description,
            extensions: new Dictionary<string, object?> { ["code"] = error.Code });
    }
}

public sealed record CreateInvitationRequest(Guid LeadId, string MeetingTypeKey);
public sealed record BookMeetingRequest(string Name, string Email, string? Phone, DateTimeOffset StartsAt, bool Extend = false, bool PrivacyAccepted = false);
public sealed record CreateHolidayRequest(DateOnly Date, string Name, bool IsBridge = false);
public sealed record CreateAdvisorRequest(string Name, string Email, string? CalendarId = null, string? UserEmail = null);
public sealed record RescheduleMeetingRequest(DateTimeOffset StartsAt);
