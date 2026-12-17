namespace GelyxLabs.Api.Endpoints;

using GelyxLabs.Api.Authorization;
using GelyxLabs.Api.Common;
using GelyxLabs.Application.Abstractions.Dispatching;
using GelyxLabs.Application.Features.Billing;
using GelyxLabs.Domain.Errors;
using Microsoft.AspNetCore.Mvc;

public sealed class BillingEndpoints : IEndpointGroup
{
    public void MapEndpoints(IEndpointRouteBuilder app)
    {
        var group = app.MapGroup("billing").WithTags("Billing");
        group.MapGet("invoices", GetInvoicesAsync).RequirePermission("billing.access").RequirePermission("billing.read");
        group.MapGet("invoices/{id:guid}", GetInvoiceAsync).RequirePermission("billing.access").RequirePermission("billing.read");
        group.MapGet("invoices/{id:guid}/xml", GetInvoiceXmlAsync).RequirePermission("billing.access").RequirePermission("billing.read");
        group.MapPost("invoices", CreateInvoiceAsync).RequirePermission("billing.access").RequirePermission("billing.create");
        group.MapPost("invoices/{id:guid}/cancel", CancelInvoiceAsync).RequirePermission("billing.access").RequirePermission("billing.cancel");
        group.MapGet("profiles/{leadId:guid}", GetProfileAsync).RequirePermission("billing.access").RequirePermission("billing.read");
    }

    private static async Task<IResult> GetInvoicesAsync([FromQuery] Guid? projectId, IDispatcher dispatcher, CancellationToken cancellationToken)
    {
        var result = await dispatcher.Send(new GetInvoicesQuery(projectId), cancellationToken);
        return Results.Ok(result.Value);
    }

    private static async Task<IResult> GetInvoiceAsync(Guid id, IDispatcher dispatcher, CancellationToken cancellationToken)
    {
        var result = await dispatcher.Send(new GetInvoiceQuery(id), cancellationToken);
        return result.IsSuccess ? Results.Ok(result.Value) : CreateProblemResult(result.Error);
    }

    private static async Task<IResult> GetInvoiceXmlAsync(Guid id, IDispatcher dispatcher, CancellationToken cancellationToken)
    {
        var result = await dispatcher.Send(new GetInvoiceQuery(id), cancellationToken);
        if (result.IsFailure) return CreateProblemResult(result.Error);
        if (string.IsNullOrWhiteSpace(result.Value!.XmlContent))
            return Results.Problem(statusCode: StatusCodes.Status404NotFound, title: "The invoice has no XML yet.");
        return Results.Text(result.Value.XmlContent, "application/xml; charset=utf-8");
    }

    private static async Task<IResult> CreateInvoiceAsync([FromBody] CreateInvoiceRequest request, IDispatcher dispatcher, CancellationToken cancellationToken)
    {
        var result = await dispatcher.Send(new CreateInvoiceCommand(
            request.ReceiptId,
            request.Receiver,
            request.PaymentForm,
            request.RetentionIsr,
            request.RetentionIva,
            request.Conditions,
            request.Concept), cancellationToken);
        return result.IsSuccess
            ? Results.Created($"/api/v1/billing/invoices/{result.Value!.Id}", result.Value)
            : CreateProblemResult(result.Error);
    }

    private static async Task<IResult> CancelInvoiceAsync(Guid id, [FromBody] CancelInvoiceRequest request, IDispatcher dispatcher, CancellationToken cancellationToken)
    {
        var result = await dispatcher.Send(new CancelInvoiceCommand(id, request.Reason), cancellationToken);
        return result.IsSuccess ? Results.Ok(result.Value) : CreateProblemResult(result.Error);
    }

    private static async Task<IResult> GetProfileAsync(Guid leadId, IDispatcher dispatcher, CancellationToken cancellationToken)
    {
        var result = await dispatcher.Send(new GetBillingProfileQuery(leadId), cancellationToken);
        return Results.Ok(result.Value);
    }

    private static IResult CreateProblemResult(Error error)
    {
        var statusCode = error.Code switch
        {
            "payment_receipt_not_found" or "invoice_not_found" => StatusCodes.Status404NotFound,
            "invoice_already_exists" or "invoice_invalid_status" => StatusCodes.Status409Conflict,
            "payment_receipt_not_verified" or "billing_issuer_not_configured" or "invalid_rfc" => StatusCodes.Status422UnprocessableEntity,
            "invoice_pac_failed" => StatusCodes.Status502BadGateway,
            _ => StatusCodes.Status400BadRequest
        };
        return Results.Problem(
            statusCode: statusCode,
            title: error.Description,
            extensions: new Dictionary<string, object?> { ["code"] = error.Code });
    }
}

public sealed record CreateInvoiceRequest(
    Guid ReceiptId,
    ReceiverInput Receiver,
    string? PaymentForm = null,
    decimal? RetentionIsr = null,
    decimal? RetentionIva = null,
    string? Conditions = null,
    string? Concept = null);

public sealed record CancelInvoiceRequest(string Reason);
