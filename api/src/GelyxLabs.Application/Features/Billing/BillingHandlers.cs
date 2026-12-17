namespace GelyxLabs.Application.Features.Billing;

using System.Text.Json;
using GelyxLabs.Application.Abstractions.Audit;
using GelyxLabs.Application.Abstractions.Security;
using GelyxLabs.Application.Abstractions.Settings;
using GelyxLabs.Application.Abstractions.Cqrs;
using GelyxLabs.Application.Features.ClientProjects;
using GelyxLabs.Domain.Common;
using GelyxLabs.Domain.Entities;

public sealed class CreateInvoiceHandler(
    IBillingRepository billing,
    IFinalQuotesRepository quotes,
    IAppSettingsService settings,
    IPacService pac,
    ICurrentUserService currentUser,
    IAuditLogger auditLogger) : ICommandHandler<CreateInvoiceCommand, InvoiceDto>
{
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);

    public async Task<Result<InvoiceDto>> Handle(CreateInvoiceCommand command, CancellationToken cancellationToken)
    {
        var receipt = await quotes.FindReceiptAsync(command.ReceiptId, cancellationToken);
        if (receipt is null) return Result.Failure<InvoiceDto>(BillingError.ReceiptNotFound);
        if (receipt.Status != "verified") return Result.Failure<InvoiceDto>(BillingError.ReceiptNotVerified);
        if (await billing.ReceiptHasInvoiceAsync(receipt.Id, cancellationToken))
            return Result.Failure<InvoiceDto>(BillingError.AlreadyInvoiced);

        var issuer = await IssuerData.LoadAsync(settings, cancellationToken);
        if (issuer.IsFailure) return Result.Failure<InvoiceDto>(issuer.Error);

        var receiver = command.Receiver;
        var rfc = receiver.Rfc.Trim().ToUpperInvariant();
        if (!IsValidRfc(rfc)) return Result.Failure<InvoiceDto>(BillingError.InvalidRfc);

        var project = await quotes.FindProjectAsync(receipt.ClientProjectId, cancellationToken);
        var lead = project?.LeadId is null ? null : await quotes.FindLeadAsync(project.LeadId.Value, cancellationToken);
        if (lead is not null)
        {
            var profile = await billing.FindProfileAsync(lead.Id, cancellationToken);
            if (profile is null)
            {
                await billing.AddProfileAsync(new BillingProfile
                {
                    LeadId = lead.Id,
                    Rfc = rfc,
                    LegalName = receiver.LegalName.Trim(),
                    TaxRegime = receiver.TaxRegime.Trim(),
                    PostalCode = receiver.PostalCode.Trim(),
                    CfdiUse = receiver.CfdiUse.Trim(),
                    Email = receiver.Email.Trim()
                }, cancellationToken);
            }
            else
            {
                profile.Rfc = rfc;
                profile.LegalName = receiver.LegalName.Trim();
                profile.TaxRegime = receiver.TaxRegime.Trim();
                profile.PostalCode = receiver.PostalCode.Trim();
                profile.CfdiUse = receiver.CfdiUse.Trim();
                profile.Email = receiver.Email.Trim();
                profile.UpdatedAt = DateTimeOffset.UtcNow;
            }
        }

        var milestone = receipt.MilestoneId is { } milestoneId
            ? await quotes.FindMilestoneAsync(milestoneId, cancellationToken)
            : null;
        var concept = string.IsNullOrWhiteSpace(command.Concept)
            ? milestone?.Concept ?? "Servicios de desarrollo digital"
            : command.Concept.Trim();
        var applyRetentions = BillingCalculator.RetentionsApplyTo(rfc);
        var amounts = BillingCalculator.FromGross(receipt.Amount, applyRetentions, command.RetentionIsr, command.RetentionIva);

        var series = issuer.Value.Series;
        var folio = await billing.NextInvoiceFolioAsync(series, cancellationToken);
        var document = new CfdiDocument(
            Series: series,
            Folio: folio,
            IssuedAt: DateTimeOffset.UtcNow,
            IssuerRfc: issuer.Value.Rfc,
            IssuerName: issuer.Value.LegalName,
            IssuerTaxRegime: issuer.Value.TaxRegime,
            IssuerPostalCode: issuer.Value.PostalCode,
            ReceiverRfc: rfc,
            ReceiverName: receiver.LegalName.Trim(),
            ReceiverTaxRegime: receiver.TaxRegime.Trim(),
            ReceiverPostalCode: receiver.PostalCode.Trim(),
            CfdiUse: receiver.CfdiUse.Trim(),
            Concepts: [new CfdiConcept(concept, 1, amounts.Subtotal)],
            Subtotal: amounts.Subtotal,
            Tax: amounts.Tax,
            RetentionIsr: amounts.RetentionIsr,
            RetentionIva: amounts.RetentionIva,
            Total: amounts.Total,
            PaymentForm: string.IsNullOrWhiteSpace(command.PaymentForm) ? "03" : command.PaymentForm.Trim(),
            PaymentMethod: "PUE",
            Currency: "MXN",
            Conditions: command.Conditions);

        var invoice = new Invoice
        {
            ClientProjectId = receipt.ClientProjectId,
            PaymentReceiptId = receipt.Id,
            LeadId = lead?.Id,
            Series = series,
            Folio = folio,
            ReceiverRfc = rfc,
            ReceiverName = receiver.LegalName.Trim(),
            ReceiverTaxRegime = receiver.TaxRegime.Trim(),
            ReceiverPostalCode = receiver.PostalCode.Trim(),
            CfdiUse = receiver.CfdiUse.Trim(),
            PaymentForm = document.PaymentForm,
            PaymentMethod = document.PaymentMethod,
            Subtotal = amounts.Subtotal,
            Tax = amounts.Tax,
            RetentionIsr = amounts.RetentionIsr,
            RetentionIva = amounts.RetentionIva,
            Total = amounts.Total,
            ItemsJson = JsonSerializer.Serialize(new[] { new { concept, quantity = 1, unitPrice = amounts.Subtotal } }, JsonOptions),
            Conditions = command.Conditions,
            CreatedByUserId = currentUser.UserId
        };

        var stamp = await pac.StampAsync(document, cancellationToken);
        if (stamp.IsFailure)
        {
            invoice.Status = "error";
            invoice.ErrorCode = stamp.Error.Code;
            await billing.AddInvoiceAsync(invoice, cancellationToken);
            await billing.SaveChangesAsync(cancellationToken);
            return Result.Failure<InvoiceDto>(stamp.Error);
        }

        invoice.Status = "stamped";
        invoice.Uuid = stamp.Value.Uuid;
        invoice.XmlContent = stamp.Value.Xml;
        invoice.PacName = stamp.Value.PacName;
        invoice.StampedAt = stamp.Value.StampedAt;
        await billing.AddInvoiceAsync(invoice, cancellationToken);
        await billing.SaveChangesAsync(cancellationToken);
        await auditLogger.LogAsync("invoice.stamped", "invoice", invoice.Id.ToString(),
            new Dictionary<string, object?>
            {
                ["uuid"] = invoice.Uuid,
                ["receiverRfc"] = invoice.ReceiverRfc,
                ["total"] = invoice.Total,
                ["receiptId"] = receipt.Id
            }, cancellationToken);
        return Result.Success(ToDto(invoice));
    }

    internal static bool IsValidRfc(string rfc) =>
        rfc.Length is 12 or 13 && rfc.All(character => char.IsLetterOrDigit(character) || character == '&');

    internal static InvoiceDto ToDto(Invoice invoice) =>
        new(invoice.Id, invoice.ClientProjectId, invoice.PaymentReceiptId, invoice.Status, invoice.Type,
            invoice.Series, invoice.Folio, invoice.Uuid, invoice.ReceiverRfc, invoice.ReceiverName, invoice.CfdiUse,
            invoice.PaymentForm, invoice.Subtotal, invoice.Tax, invoice.RetentionIsr, invoice.RetentionIva,
            invoice.Total, invoice.PacName, invoice.CreatedAt, invoice.StampedAt, invoice.CancelledAt);
}

public sealed class CancelInvoiceHandler(IBillingRepository billing, IPacService pac, IAuditLogger auditLogger)
    : ICommandHandler<CancelInvoiceCommand, InvoiceDto>
{
    public async Task<Result<InvoiceDto>> Handle(CancelInvoiceCommand command, CancellationToken cancellationToken)
    {
        var invoice = await billing.FindInvoiceAsync(command.Id, cancellationToken);
        if (invoice is null) return Result.Failure<InvoiceDto>(BillingError.InvoiceNotFound);
        if (invoice.Status != "stamped" || string.IsNullOrWhiteSpace(invoice.Uuid))
            return Result.Failure<InvoiceDto>(BillingError.InvalidStatus);

        var cancel = await pac.CancelAsync(invoice.Uuid, command.Reason, cancellationToken);
        if (cancel.IsFailure) return Result.Failure<InvoiceDto>(cancel.Error);

        invoice.Status = "cancelled";
        invoice.CancelReason = command.Reason;
        invoice.CancelledAt = DateTimeOffset.UtcNow;
        await billing.SaveChangesAsync(cancellationToken);
        await auditLogger.LogAsync("invoice.cancelled", "invoice", invoice.Id.ToString(),
            new Dictionary<string, object?> { ["uuid"] = invoice.Uuid, ["reason"] = command.Reason }, cancellationToken);
        return Result.Success(CreateInvoiceHandler.ToDto(invoice));
    }
}

public sealed class GetInvoicesHandler(IBillingRepository billing)
    : IQueryHandler<GetInvoicesQuery, IReadOnlyList<InvoiceDto>>
{
    public async Task<Result<IReadOnlyList<InvoiceDto>>> Handle(GetInvoicesQuery query, CancellationToken cancellationToken)
    {
        var invoices = await billing.GetInvoicesAsync(query.ClientProjectId, cancellationToken);
        return Result.Success<IReadOnlyList<InvoiceDto>>(invoices.Select(CreateInvoiceHandler.ToDto).ToArray());
    }
}

public sealed class GetInvoiceHandler(IBillingRepository billing)
    : IQueryHandler<GetInvoiceQuery, InvoiceDetailDto>
{
    public async Task<Result<InvoiceDetailDto>> Handle(GetInvoiceQuery query, CancellationToken cancellationToken)
    {
        var invoice = await billing.FindInvoiceAsync(query.Id, cancellationToken);
        if (invoice is null) return Result.Failure<InvoiceDetailDto>(BillingError.InvoiceNotFound);
        return Result.Success(new InvoiceDetailDto(CreateInvoiceHandler.ToDto(invoice), invoice.ItemsJson,
            invoice.Conditions, invoice.CancelReason, invoice.XmlContent, invoice.ErrorCode));
    }
}

public sealed class GetBillingProfileHandler(IBillingRepository billing)
    : IQueryHandler<GetBillingProfileQuery, BillingProfileDto?>
{
    public async Task<Result<BillingProfileDto?>> Handle(GetBillingProfileQuery query, CancellationToken cancellationToken)
    {
        var profile = await billing.FindProfileAsync(query.LeadId, cancellationToken);
        return Result.Success(profile is null
            ? null
            : new BillingProfileDto(profile.Rfc, profile.LegalName, profile.TaxRegime, profile.PostalCode, profile.CfdiUse, profile.Email));
    }
}

/// <summary>Issuer fiscal data lives in settings (not in the repository).</summary>
internal sealed record IssuerData(string Rfc, string LegalName, string TaxRegime, string PostalCode, string Email, string Series)
{
    public static async Task<Result<IssuerData>> LoadAsync(IAppSettingsService settings, CancellationToken cancellationToken)
    {
        async Task<string> Get(string key)
        {
            var value = (await settings.GetAsync(key, cancellationToken))?.Value ?? string.Empty;
            if (value.Length >= 2 && value.StartsWith('"') && value.EndsWith('"'))
            {
                try { return JsonSerializer.Deserialize<string>(value) ?? string.Empty; } catch (JsonException) { }
            }
            return value;
        }

        var data = new IssuerData(
            (await Get("billing.rfc")).Trim().ToUpperInvariant(),
            (await Get("billing.legalName")).Trim(),
            (await Get("billing.taxRegime")).Trim(),
            (await Get("billing.postalCode")).Trim(),
            (await Get("billing.email")).Trim(),
            string.IsNullOrWhiteSpace(await Get("billing.series")) ? "A" : (await Get("billing.series")).Trim());
        return data.Rfc.Length is 12 or 13 && data.LegalName.Length > 0 && data.TaxRegime.Length > 0 && data.PostalCode.Length > 0
            ? Result.Success(data)
            : Result.Failure<IssuerData>(BillingError.IssuerNotConfigured);
    }
}
