namespace GelyxLabs.Api.Endpoints;

using GelyxLabs.Api.Authorization;
using GelyxLabs.Api.Common;
using GelyxLabs.Application.Abstractions.Dispatching;
using GelyxLabs.Application.Features.ClientProjects;
using GelyxLabs.Application.Features.Nps;
using GelyxLabs.Domain.Errors;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Configuration;
using System.Text.Json;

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
        group.MapPost("{id:guid}/final-quotes", SaveFinalQuoteAsync).RequirePermission("client-projects.update");
        group.MapGet("{id:guid}/final-quotes", GetFinalQuotesAsync).RequirePermission("client-projects.read");
        group.MapPost("final-quotes/{quoteId:guid}/send", SendFinalQuoteAsync).RequirePermission("client-projects.update");
        group.MapPost("final-quotes/{quoteId:guid}/sign", SignFinalQuoteAsync).RequirePermission("client-projects.sign");
        group.MapGet("{id:guid}/receipts", GetReceiptsAsync).RequirePermission("client-projects.read");
        group.MapGet("{id:guid}/milestones", GetMilestonesAsync).RequirePermission("client-projects.read");
        group.MapPut("milestones/{id:guid}/status", UpdateMilestoneStatusAsync).RequirePermission("client-projects.update");
        group.MapPost("milestones/{id:guid}/payment", CreateMilestonePaymentLinkAsync).RequirePermission("client-projects.update");
        group.MapPut("payment-receipts/{id:guid}/status", VerifyReceiptAsync).RequirePermission("client-projects.update");
        group.MapGet("quote-signatures/{id:guid}/document", GetSignatureDocumentAsync).RequirePermission("client-projects.read");
        group.MapPost("{id:guid}/nps", SendNpsAsync).RequirePermission("client-projects.update");
        group.MapGet("nps", GetNpsAsync).RequirePermission("client-projects.read");

        var publicGroup = app.MapGroup("public/intake").WithTags("Public intake");
        publicGroup.MapGet("{token}", GetPublicAsync).AllowAnonymous();
        publicGroup.MapPut("{token}/items/{itemId:guid}", SaveItemAsync).AllowAnonymous().RequireRateLimiting("public");
        publicGroup.MapPost("{token}/items/{itemId:guid}/file", UploadIntakeFileAsync).AllowAnonymous().RequireRateLimiting("public").DisableAntiforgery();
        publicGroup.MapPost("{token}/submit", SubmitAsync).AllowAnonymous().RequireRateLimiting("public");

        var quotesGroup = app.MapGroup("public/quotes").WithTags("Public quotes");
        quotesGroup.MapGet("{token}", GetPublicQuoteAsync).AllowAnonymous();
        quotesGroup.MapGet("{token}/contract", GetPublicContractAsync).AllowAnonymous();
        quotesGroup.MapPost("{token}/sign", SignClientQuoteAsync).AllowAnonymous().RequireRateLimiting("public");
        quotesGroup.MapPost("{token}/receipt", RegisterReceiptAsync).AllowAnonymous().RequireRateLimiting("public");
        quotesGroup.MapPost("{token}/reject", RejectQuoteAsync).AllowAnonymous().RequireRateLimiting("public");
        quotesGroup.MapPost("{token}/otp", SendOtpAsync).AllowAnonymous().RequireRateLimiting("public");
        quotesGroup.MapPost("{token}/receipt/file", UploadReceiptFileAsync).AllowAnonymous().RequireRateLimiting("public").DisableAntiforgery();
        quotesGroup.MapPost("{token}/milestones/{milestoneId:guid}/payment", CreatePublicPaymentLinkAsync).AllowAnonymous().RequireRateLimiting("public");

        var paymentsGroup = app.MapGroup("public/payments").WithTags("Public payments");
        paymentsGroup.MapPost("mercadopago", MercadoPagoWebhookAsync).AllowAnonymous().RequireRateLimiting("public");

        var filesGroup = app.MapGroup("public/files").WithTags("Public files");
        filesGroup.MapGet("{id:guid}", GetFileAsync).AllowAnonymous();

        var npsGroup = app.MapGroup("public/nps").WithTags("Public NPS");
        npsGroup.MapGet("{token}", GetPublicNpsAsync).AllowAnonymous();
        npsGroup.MapPost("{token}", SubmitNpsAsync).AllowAnonymous().RequireRateLimiting("public");
    }

    private static async Task<IResult> CreateAsync([FromBody] CreateClientProjectRequest request, IDispatcher dispatcher, CancellationToken cancellationToken)
    {
        var result = await dispatcher.Send(new CreateClientProjectCommand(request.LeadId), cancellationToken);
        return result.IsSuccess ? Results.Created($"/api/v1/client-projects/{result.Value!.Id}", result.Value) : CreateProblemResult(result.Error);
    }

    private static async Task<IResult> GetAllAsync(IDispatcher dispatcher, [FromQuery] int page, [FromQuery] int pageSize,
        [FromQuery] string? search, [FromQuery] string? status, CancellationToken cancellationToken)
    {
        var result = await dispatcher.Send(new GetClientProjectsQuery(page <= 0 ? 1 : page, pageSize <= 0 ? 10 : pageSize, search, status), cancellationToken);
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

    private static async Task<IResult> SaveFinalQuoteAsync(Guid id, [FromBody] SaveFinalQuoteRequest request, IDispatcher dispatcher, CancellationToken cancellationToken)
    {
        var result = await dispatcher.Send(new SaveFinalQuoteCommand(id, request.Items, request.TaxRate, request.DepositAmount, request.Conditions, request.Plan, request.EstimatedDeliveryAt), cancellationToken);
        return result.IsSuccess ? Results.Ok(result.Value) : CreateProblemResult(result.Error);
    }

    private static async Task<IResult> GetFinalQuotesAsync(Guid id, IDispatcher dispatcher, CancellationToken cancellationToken)
    {
        var result = await dispatcher.Send(new GetFinalQuotesQuery(id), cancellationToken);
        return Results.Ok(result.Value);
    }

    private static async Task<IResult> SendFinalQuoteAsync(Guid quoteId, IDispatcher dispatcher, CancellationToken cancellationToken)
    {
        var result = await dispatcher.Send(new SendFinalQuoteCommand(quoteId), cancellationToken);
        return result.IsSuccess ? Results.Ok(result.Value) : CreateProblemResult(result.Error);
    }

    private static async Task<IResult> SignFinalQuoteAsync(Guid quoteId, HttpContext context, IDispatcher dispatcher, CancellationToken cancellationToken)
    {
        var forwarded = context.Request.Headers["X-Forwarded-For"].FirstOrDefault()?.Split(',')[0].Trim();
        var ip = string.IsNullOrWhiteSpace(forwarded) ? context.Connection.RemoteIpAddress?.ToString() : forwarded;
        var result = await dispatcher.Send(new SignFinalQuoteCommand(quoteId, ip, context.Request.Headers.UserAgent.ToString()), cancellationToken);
        return result.IsSuccess ? Results.Ok(result.Value) : CreateProblemResult(result.Error);
    }

    private static async Task<IResult> GetReceiptsAsync(Guid id, IDispatcher dispatcher, CancellationToken cancellationToken)
    {
        var result = await dispatcher.Send(new GetReceiptsQuery(id), cancellationToken);
        return Results.Ok(result.Value);
    }

    private static async Task<IResult> GetMilestonesAsync(Guid id, IDispatcher dispatcher, CancellationToken cancellationToken)
    {
        var result = await dispatcher.Send(new GetMilestonesQuery(id), cancellationToken);
        return Results.Ok(result.Value);
    }

    private static async Task<IResult> UpdateMilestoneStatusAsync(Guid id, [FromBody] UpdateMilestoneStatusRequest request, IDispatcher dispatcher, CancellationToken cancellationToken)
    {
        var result = await dispatcher.Send(new UpdateMilestoneStatusCommand(id, request.Status, request.Reason), cancellationToken);
        return result.IsSuccess ? Results.Ok(result.Value) : CreateProblemResult(result.Error);
    }

    private static async Task<IResult> CreateMilestonePaymentLinkAsync(Guid id, IDispatcher dispatcher, CancellationToken cancellationToken)
    {
        var result = await dispatcher.Send(new CreateAdminMilestonePaymentCommand(id), cancellationToken);
        return result.IsSuccess ? Results.Ok(result.Value) : CreateProblemResult(result.Error);
    }

    private static async Task<IResult> CreatePublicPaymentLinkAsync(string token, Guid milestoneId, IDispatcher dispatcher, CancellationToken cancellationToken)
    {
        var result = await dispatcher.Send(new CreateQuoteMilestonePaymentCommand(token, milestoneId), cancellationToken);
        return result.IsSuccess ? Results.Ok(result.Value) : CreateProblemResult(result.Error);
    }

    private static async Task<IResult> MercadoPagoWebhookAsync(HttpRequest request, IDispatcher dispatcher, IConfiguration configuration, CancellationToken cancellationToken)
    {
        var type = request.Query["type"].ToString();
        var dataId = request.Query["data.id"].ToString();
        if (string.IsNullOrEmpty(type) || string.IsNullOrEmpty(dataId))
        {
            try
            {
                using var document = await JsonDocument.ParseAsync(request.Body, cancellationToken: cancellationToken);
                var root = document.RootElement;
                if (string.IsNullOrEmpty(type) && root.TryGetProperty("type", out var typeElement)) type = typeElement.GetString();
                if (string.IsNullOrEmpty(dataId) && root.TryGetProperty("data", out var data) && data.TryGetProperty("id", out var idElement))
                    dataId = idElement.ValueKind == JsonValueKind.Number ? idElement.GetRawText() : idElement.GetString();
            }
            catch (JsonException)
            {
                return Results.Ok(new { received = true });
            }
        }

        if (!string.Equals(type, "payment", StringComparison.OrdinalIgnoreCase) || string.IsNullOrEmpty(dataId))
            return Results.Ok(new { received = true });

        var signature = request.Headers["x-signature"].ToString();
        var requestId = request.Headers["x-request-id"].ToString();
        if (!MercadoPagoSignature.IsValid(configuration["MercadoPago:WebhookSecret"], dataId, requestId, signature))
            return Results.Problem(statusCode: StatusCodes.Status401Unauthorized, title: "Invalid Mercado Pago signature");

        await dispatcher.Send(new ProcessMercadoPagoPaymentCommand(dataId), cancellationToken);
        return Results.Ok(new { received = true });
    }

    private static async Task<IResult> VerifyReceiptAsync(Guid id, [FromBody] VerifyReceiptRequest request, IDispatcher dispatcher, CancellationToken cancellationToken)
    {
        var result = await dispatcher.Send(new VerifyReceiptCommand(id, request.Status), cancellationToken);
        return result.IsSuccess ? Results.Ok(result.Value) : CreateProblemResult(result.Error);
    }

    private static async Task<IResult> GetPublicQuoteAsync(string token, IDispatcher dispatcher, CancellationToken cancellationToken)
    {
        var result = await dispatcher.Send(new GetPublicQuoteQuery(token), cancellationToken);
        return result.IsSuccess ? Results.Ok(result.Value) : CreateProblemResult(result.Error);
    }

    private static async Task<IResult> GetPublicContractAsync(string token, IDispatcher dispatcher, CancellationToken cancellationToken)
    {
        var result = await dispatcher.Send(new GetPublicContractQuery(token), cancellationToken);
        return result.IsSuccess ? Results.Text(result.Value.Html, "text/html; charset=utf-8") : CreateProblemResult(result.Error);
    }

    private static async Task<IResult> SignClientQuoteAsync(string token, [FromBody] SignClientQuoteRequest request, HttpContext context, IDispatcher dispatcher, CancellationToken cancellationToken)
    {
        var forwarded = context.Request.Headers["X-Forwarded-For"].FirstOrDefault()?.Split(',')[0].Trim();
        var ip = string.IsNullOrWhiteSpace(forwarded) ? context.Connection.RemoteIpAddress?.ToString() : forwarded;
        var userAgent = context.Request.Headers.UserAgent.ToString();
        var result = await dispatcher.Send(new SignClientQuoteCommand(token, request.Name, request.Rfc, request.Email, request.Position, ip, userAgent, request.Code), cancellationToken);
        return result.IsSuccess ? Results.Ok(result.Value) : CreateProblemResult(result.Error);
    }

    private static async Task<IResult> RegisterReceiptAsync(string token, [FromBody] RegisterReceiptRequest request, IDispatcher dispatcher, CancellationToken cancellationToken)
    {
        var result = await dispatcher.Send(new RegisterReceiptCommand(token, request.Amount, request.Reference, request.Link, request.MilestoneId), cancellationToken);
        return result.IsSuccess ? Results.Created("/api/v1/public/quotes", result.Value) : CreateProblemResult(result.Error);
    }

    private static async Task<IResult> GetSignatureDocumentAsync(Guid id, IDispatcher dispatcher, CancellationToken cancellationToken)
    {
        var result = await dispatcher.Send(new GetQuoteSignatureDocumentQuery(id), cancellationToken);
        return result.IsSuccess ? Results.Content(result.Value!, "text/html; charset=utf-8") : CreateProblemResult(result.Error);
    }

    private static async Task<IResult> UploadIntakeFileAsync(string token, Guid itemId, IFormFile file, IDispatcher dispatcher, CancellationToken cancellationToken)
    {
        using var memory = new MemoryStream();
        await file.CopyToAsync(memory, cancellationToken);
        var result = await dispatcher.Send(new UploadIntakeFileCommand(token, itemId, file.FileName, file.ContentType, memory.ToArray()), cancellationToken);
        return result.IsSuccess ? Results.Ok(result.Value) : CreateProblemResult(result.Error);
    }

    private static async Task<IResult> UploadReceiptFileAsync(string token, IFormFile file, [FromForm] decimal amount, [FromForm] string? reference, [FromForm] Guid? milestoneId, IDispatcher dispatcher, CancellationToken cancellationToken)
    {
        using var memory = new MemoryStream();
        await file.CopyToAsync(memory, cancellationToken);
        var result = await dispatcher.Send(new UploadReceiptFileCommand(token, amount, reference, file.FileName, file.ContentType, memory.ToArray(), milestoneId), cancellationToken);
        return result.IsSuccess ? Results.Created("/api/v1/public/files", result.Value) : CreateProblemResult(result.Error);
    }

    private static async Task<IResult> GetFileAsync(Guid id, [FromQuery] string token, IDispatcher dispatcher, CancellationToken cancellationToken)
    {
        var result = await dispatcher.Send(new GetPublicFileQuery(id, token), cancellationToken);
        return result.IsSuccess
            ? Results.File(result.Value!.Content, result.Value.ContentType, result.Value.FileName)
            : CreateProblemResult(result.Error);
    }

    private static async Task<IResult> RejectQuoteAsync(string token, [FromBody] RejectQuoteRequest request, IDispatcher dispatcher, CancellationToken cancellationToken)
    {
        var result = await dispatcher.Send(new RejectFinalQuoteCommand(token, request.Reason), cancellationToken);
        return result.IsSuccess ? Results.Ok(result.Value) : CreateProblemResult(result.Error);
    }

    private static async Task<IResult> SendOtpAsync(string token, IDispatcher dispatcher, CancellationToken cancellationToken)
    {
        var result = await dispatcher.Send(new SendQuoteOtpCommand(token), cancellationToken);
        return result.IsSuccess ? Results.Ok(new { sent = true }) : CreateProblemResult(result.Error);
    }

    private static async Task<IResult> SendNpsAsync(Guid id, IDispatcher dispatcher, CancellationToken cancellationToken)
    {
        var result = await dispatcher.Send(new SendNpsSurveyCommand(id), cancellationToken);
        return result.IsSuccess ? Results.Ok(result.Value) : CreateProblemResult(result.Error);
    }

    private static async Task<IResult> GetNpsAsync(IDispatcher dispatcher, CancellationToken cancellationToken)
    {
        var result = await dispatcher.Send(new GetNpsQuery(), cancellationToken);
        return Results.Ok(result.Value);
    }

    private static async Task<IResult> GetPublicNpsAsync(string token, IDispatcher dispatcher, CancellationToken cancellationToken)
    {
        var result = await dispatcher.Send(new GetPublicNpsQuery(token), cancellationToken);
        return result.IsSuccess ? Results.Ok(result.Value) : CreateProblemResult(result.Error);
    }

    private static async Task<IResult> SubmitNpsAsync(string token, [FromBody] SubmitNpsRequest request, IDispatcher dispatcher, CancellationToken cancellationToken)
    {
        var result = await dispatcher.Send(new SubmitNpsCommand(token, request.Score, request.Comment), cancellationToken);
        return result.IsSuccess ? Results.Ok(result.Value) : CreateProblemResult(result.Error);
    }

    private static IResult CreateProblemResult(Error error)
    {
        var statusCode = error.Code switch
        {
            "client_project_not_found" or "intake_not_found" or "intake_item_not_found" or "lead_not_found" or "final_quote_not_found" or "payment_receipt_not_found" or "payment_milestone_not_found" or "file_not_found" => StatusCodes.Status404NotFound,
            "payment_provider_unavailable" => StatusCodes.Status502BadGateway,
            "intake_closed" or "intake_required_pending" or "final_quote_not_sent" or "final_quote_client_signed" or "final_quote_gelyx_signed"
                or "final_quote_client_signature_required" or "final_quote_not_signed" or "final_quote_not_rejectable" => StatusCodes.Status409Conflict,
            "final_quote_token_expired" or "intake_token_expired" => StatusCodes.Status410Gone,
            "otp_required" or "otp_expired" or "otp_too_many_attempts" or "final_quote_not_signable" => StatusCodes.Status409Conflict,
            "nps_not_found" => StatusCodes.Status404NotFound,
            "nps_already_answered" => StatusCodes.Status409Conflict,
            "nps_invalid_score" or "nps_email_required" => StatusCodes.Status422UnprocessableEntity,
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
public sealed record SaveFinalQuoteRequest(IReadOnlyList<FinalQuoteItemDto> Items, decimal TaxRate, decimal DepositAmount, string? Conditions, IReadOnlyList<PaymentPlanItemDto>? Plan = null, DateTimeOffset? EstimatedDeliveryAt = null);
public sealed record SignClientQuoteRequest(string Name, string Rfc, string? Email, string? Position, string? Code);
public sealed record RegisterReceiptRequest(decimal Amount, string? Reference, string? Link, Guid? MilestoneId = null);
public sealed record UpdateMilestoneStatusRequest(string Status, string? Reason = null);
public sealed record VerifyReceiptRequest(string Status);
public sealed record RejectQuoteRequest(string Reason);
public sealed record SubmitNpsRequest(int Score, string? Comment);
