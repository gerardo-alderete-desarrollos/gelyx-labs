namespace GelyxLabs.Application.Features.ClientProjects;

using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using GelyxLabs.Application.Abstractions.Audit;
using GelyxLabs.Application.Abstractions.Cqrs;
using GelyxLabs.Application.Abstractions.Email;
using GelyxLabs.Application.Abstractions.Security;
using GelyxLabs.Application.Abstractions.Settings;
using GelyxLabs.Application.Features.Leads;
using GelyxLabs.Application.Features.Notifications;
using GelyxLabs.Domain.Common;
using GelyxLabs.Domain.Errors;
using GelyxLabs.Domain.Entities;
using Microsoft.Extensions.Configuration;

internal static class FinalQuoteText
{
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);

    public static string ItemsJson(IReadOnlyList<FinalQuoteItemDto> items) =>
        JsonSerializer.Serialize(items.Select(i => new { concept = i.Concept.Trim(), quantity = i.Quantity, unitPrice = i.UnitPrice }), JsonOptions);

    public static string DocumentHash(FinalQuote quote)
    {
        // The informational annex (bank lines, contact details, privacy link) is intentionally excluded:
        // it is operational information that can change without altering the signed agreement.
        var canonical = $"{quote.ClientProjectId}|{quote.Version}|{quote.ItemsJson}|{quote.Subtotal:0.00}|{quote.Tax:0.00}|{quote.Total:0.00}|{quote.DepositAmount:0.00}|{quote.Conditions}|{quote.EstimatedDeliveryAt:O}";
        return Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(canonical))).ToLowerInvariant();
    }

    public static string Money(decimal value) => value.ToString("N2");

    public static PaymentMilestoneDto MapMilestone(PaymentMilestone milestone) =>
        new(milestone.Id, milestone.Concept, milestone.Percentage, milestone.Amount, milestone.TriggerType,
            milestone.TriggerStatus, milestone.DueAt, milestone.Status, milestone.PaidAt, milestone.SortOrder);

    public static async Task<IReadOnlyList<string>> BankLinesAsync(IAppSettingsService settings, CancellationToken cancellationToken)
    {
        (string Key, string Label)[] fields =
        [
            ("payments.bankName", "Banco"),
            ("payments.accountHolder", "Beneficiario"),
            ("payments.rfc", "RFC"),
            ("payments.accountNumber", "Cuenta"),
            ("payments.clabe", "CLABE"),
            ("payments.referencePrefix", "Referencia")
        ];
        var lines = new List<string>();
        foreach (var (key, label) in fields)
        {
            var value = await settings.GetAsync(key, cancellationToken);
            var decoded = value is null ? null : DecodeSetting(value.Value);
            if (!string.IsNullOrWhiteSpace(decoded) && decoded != "null")
            {
                lines.Add($"{label}: {decoded}");
            }
        }
        return lines;
    }

    /// <summary>Renders the immutable document that is stored with each signature.</summary>
    public static string Snapshot(FinalQuote quote, string signerType, string signerName, string? signerRfc, DateTimeOffset signedAt, string hash)
    {
        var signer = signerType == "client" ? "Cliente" : "GELYX Labs";
        var html = $"""
            <html><head><meta charset="utf-8"><title>Cotización final v{quote.Version} - GELYX Labs</title></head>
            <body style="font-family:Arial,sans-serif;max-width:760px;margin:24px auto;color:#111">
            <h1>GELYX Labs · Cotización final</h1>
            <p><strong>Versión:</strong> {quote.Version} · <strong>Fecha de la firma:</strong> {signedAt:yyyy-MM-dd HH:mm} UTC</p>
            <h2>Partidas</h2>
            <pre style="white-space:pre-wrap">{System.Net.WebUtility.HtmlEncode(quote.ItemsJson)}</pre>
            <p><strong>Subtotal:</strong> ${Money(quote.Subtotal)} MXN · <strong>IVA:</strong> ${Money(quote.Tax)} MXN · <strong>Total:</strong> ${Money(quote.Total)} MXN</p>
            <p><strong>Anticipo:</strong> ${Money(quote.DepositAmount)} MXN</p>
            <h2>Condiciones</h2>
            <pre style="white-space:pre-wrap">{System.Net.WebUtility.HtmlEncode(quote.Conditions ?? "-")}</pre>
            <hr/>
            <h2>Firma</h2>
            <p><strong>{signer}</strong>: {System.Net.WebUtility.HtmlEncode(signerName)}{(string.IsNullOrWhiteSpace(signerRfc) ? "" : $" · RFC {System.Net.WebUtility.HtmlEncode(signerRfc)}")}</p>
            <p>Firmado electrónicamente el {signedAt:yyyy-MM-dd HH:mm:ss} UTC</p>
            <p style="word-break:break-all"><strong>Huella SHA-256:</strong> {hash}</p>
            </body></html>
            """;
        return html;
    }

    private static readonly System.Text.RegularExpressions.Regex RfcPattern =
        new("^[A-ZÑ&]{3,4}[0-9]{6}[A-Z0-9]{3}$", System.Text.RegularExpressions.RegexOptions.Compiled);

    public static bool IsValidRfc(string rfc) => RfcPattern.IsMatch(rfc.Trim().ToUpperInvariant());

    public static bool IsTokenExpired(FinalQuote quote, DateTimeOffset now) =>
        quote.TokenExpiresAt is not null && quote.TokenExpiresAt < now;

    private static string DecodeSetting(string value)
    {
        if (value.Length >= 2 && value.StartsWith('"') && value.EndsWith('"'))
        {
            try { return JsonSerializer.Deserialize<string>(value) ?? string.Empty; } catch (JsonException) { }
        }
        return value;
    }
}

public sealed class SaveFinalQuoteHandler : ICommandHandler<SaveFinalQuoteCommand, FinalQuoteDto>
{
    private readonly IFinalQuotesRepository _repository;
    private readonly IAuditLogger _auditLogger;
    private readonly IAppSettingsService _settings;

    public SaveFinalQuoteHandler(IFinalQuotesRepository repository, IAuditLogger auditLogger, IAppSettingsService settings)
    {
        _repository = repository;
        _auditLogger = auditLogger;
        _settings = settings;
    }

    public async Task<Result<FinalQuoteDto>> Handle(SaveFinalQuoteCommand command, CancellationToken cancellationToken)
    {
        if (command.Items.Count == 0) return Result.Failure<FinalQuoteDto>(FinalQuotesError.EmptyItems);
        var project = await _repository.FindProjectAsync(command.ClientProjectId, cancellationToken);
        if (project is null) return Result.Failure<FinalQuoteDto>(FinalQuotesError.ProjectNotFound);

        var subtotal = Math.Round(command.Items.Sum(i => i.Quantity * i.UnitPrice), 2);
        var tax = Math.Round(subtotal * command.TaxRate / 100m, 2);
        if (command.DepositAmount < 0 || command.DepositAmount > subtotal + tax)
            return Result.Failure<FinalQuoteDto>(FinalQuotesError.InvalidDeposit);
        var existing = await _repository.GetFinalQuotesAsync(project.Id, cancellationToken);
        var quote = existing.FirstOrDefault(q => q.Status == FinalQuoteStatuses.Draft);
        if (quote is null)
        {
            foreach (var previous in existing.Where(q => q.Status != FinalQuoteStatuses.Superseded))
            {
                previous.Status = FinalQuoteStatuses.Superseded;
            }
            quote = new FinalQuote
            {
                ClientProjectId = project.Id,
                Version = existing.Count == 0 ? 1 : existing.Max(q => q.Version) + 1,
                Token = IntakeTemplate.CreateToken(),
                Folio = await _repository.NextQuoteFolioAsync(cancellationToken)
            };
            await _repository.AddFinalQuoteAsync(quote, cancellationToken);
        }

        quote.ItemsJson = FinalQuoteText.ItemsJson(command.Items);
        quote.Subtotal = subtotal;
        quote.Tax = tax;
        quote.Total = subtotal + tax;
        quote.DepositAmount = Math.Round(command.DepositAmount, 2);
        quote.Conditions = command.Conditions?.Trim();
        quote.EstimatedDeliveryAt = command.EstimatedDeliveryAt;
        quote.DocumentHash = FinalQuoteText.DocumentHash(quote);

        var plan = command.Plan is { Count: > 0 }
            ? command.Plan
            : PaymentPlanCalculator.ParseTemplate((await _settings.GetAsync("payments.planTemplate", cancellationToken))?.Value);
        var milestones = PaymentPlanCalculator.BuildMilestones(project.Id, quote.Id, quote.Total, plan);
        if (milestones.Count == 0 || milestones.Sum(m => m.Amount) != quote.Total)
            return Result.Failure<FinalQuoteDto>(FinalQuotesError.InvalidPlan);

        // Milestones whose project status already happened are due immediately.
        foreach (var milestone in milestones.Where(m => m.TriggerType == "status" && m.TriggerStatus == project.Status))
        {
            milestone.Status = "due";
            milestone.DueAt ??= DateTimeOffset.UtcNow;
        }

        var existingMilestones = await _repository.GetMilestonesByQuoteAsync(quote.Id, cancellationToken);
        var receipts = await _repository.GetReceiptsAsync(project.Id, cancellationToken);
        var hasLinkedReceipts = receipts.Any(r => r.MilestoneId is not null && existingMilestones.Any(m => m.Id == r.MilestoneId));
        if (hasLinkedReceipts)
        {
            // Never regenerate a plan that already has receipts: it would orphan them.
            if (!PaymentPlanCalculator.SamePlan(existingMilestones, milestones))
                return Result.Failure<FinalQuoteDto>(FinalQuotesError.PlanLocked);
        }
        else
        {
            if (existingMilestones.Count > 0)
                await _repository.RemoveMilestonesAsync(existingMilestones, cancellationToken);
            await _repository.AddMilestonesAsync(milestones, cancellationToken);
        }

        await _repository.SaveChangesAsync(cancellationToken);
        await _auditLogger.LogAsync("final_quote.saved", "final_quote", quote.Id.ToString(),
            new Dictionary<string, object?> { ["quoteId"] = quote.Id, ["total"] = quote.Total }, cancellationToken);
        return Result.Success(await ToDtoAsync(quote, cancellationToken));
    }

    private async Task<FinalQuoteDto> ToDtoAsync(FinalQuote quote, CancellationToken cancellationToken)
    {
        var signatures = await _repository.GetSignaturesAsync(quote.Id, cancellationToken);
        var milestones = await _repository.GetMilestonesByQuoteAsync(quote.Id, cancellationToken);
        return new FinalQuoteDto(quote.Id, quote.ClientProjectId, quote.Version, quote.Status, quote.ItemsJson,
            quote.Subtotal, quote.Tax, quote.Total, quote.DepositAmount, quote.Conditions, quote.DocumentHash,
            quote.CreatedAt, quote.SentAt, signatures.Select(MapSignature).ToArray(),
            milestones.Select(FinalQuoteText.MapMilestone).ToArray(), quote.Folio, quote.EstimatedDeliveryAt);
    }

    internal static QuoteSignatureDto MapSignature(QuoteSignature signature) =>
        new(signature.Id, signature.SignerType, signature.SignerName, signature.SignerRfc, signature.SignedAt, signature.DocumentHash);
}

public sealed class SendFinalQuoteHandler : ICommandHandler<SendFinalQuoteCommand, FinalQuoteDto>
{
    private readonly IFinalQuotesRepository _repository;
    private readonly IEmailQueue _emailQueue;
    private readonly IConfiguration _configuration;

    public SendFinalQuoteHandler(IFinalQuotesRepository repository, IEmailQueue emailQueue, IConfiguration configuration)
    {
        _repository = repository;
        _emailQueue = emailQueue;
        _configuration = configuration;
    }

    public async Task<Result<FinalQuoteDto>> Handle(SendFinalQuoteCommand command, CancellationToken cancellationToken)
    {
        var quote = await _repository.FindFinalQuoteAsync(command.QuoteId, cancellationToken);
        if (quote is null) return Result.Failure<FinalQuoteDto>(FinalQuotesError.QuoteNotFound);
        if (quote.Status is FinalQuoteStatuses.SignedByClient or FinalQuoteStatuses.SignedBoth or FinalQuoteStatuses.Superseded)
            return Result.Failure<FinalQuoteDto>(FinalQuotesError.AlreadySignedByClient);

        quote.DocumentHash = FinalQuoteText.DocumentHash(quote);
        quote.Status = FinalQuoteStatuses.Sent;
        quote.SentAt = DateTimeOffset.UtcNow;
        quote.LockedAt = DateTimeOffset.UtcNow;
        quote.TokenExpiresAt = DateTimeOffset.UtcNow.AddDays(30);
        await _repository.SaveChangesAsync(cancellationToken);

        var project = await _repository.FindProjectAsync(quote.ClientProjectId, cancellationToken);
        var lead = project?.LeadId is null ? null : await _repository.FindLeadAsync(project.LeadId.Value, cancellationToken);
        if (lead is not null && !string.IsNullOrWhiteSpace(lead.Email))
        {
            var baseUrl = (_configuration["Web:PublicBaseUrl"] ?? "https://gelyxs-labs.vercel.app").TrimEnd('/');
            var link = $"{baseUrl}/firma/{quote.Token}";
            var html = EmailLayout.Wrap(
                "Tu cotización final está lista para firma",
                $"""
                <p>Hola {System.Net.WebUtility.HtmlEncode(lead.Name)},</p>
                <p>Este es el resumen de lo acordado en tu reunión con GELYX Labs:</p>
                <ul>
                  <li><strong>Subtotal:</strong> ${FinalQuoteText.Money(quote.Subtotal)} MXN</li>
                  <li><strong>IVA:</strong> ${FinalQuoteText.Money(quote.Tax)} MXN</li>
                  <li><strong>Total:</strong> ${FinalQuoteText.Money(quote.Total)} MXN</li>
                  <li><strong>Anticipo:</strong> ${FinalQuoteText.Money(quote.DepositAmount)} MXN</li>
                </ul>
                <p>Revisa las condiciones y firma digitalmente. Una vez firmada por ambas partes te enviaremos los datos de transferencia.</p>
                """,
                "Firmar cotización", link);
            await _emailQueue.EnqueueAsync(new EmailMessage(lead.Email, $"Cotización final{(string.IsNullOrWhiteSpace(quote.Folio) ? "" : " " + quote.Folio)} para firma - GELYX Labs", html, "es"), cancellationToken);
        }

        var signatures = await _repository.GetSignaturesAsync(quote.Id, cancellationToken);
        var milestones = await _repository.GetMilestonesByQuoteAsync(quote.Id, cancellationToken);
        return Result.Success(new FinalQuoteDto(quote.Id, quote.ClientProjectId, quote.Version, quote.Status, quote.ItemsJson,
            quote.Subtotal, quote.Tax, quote.Total, quote.DepositAmount, quote.Conditions, quote.DocumentHash,
            quote.CreatedAt, quote.SentAt, signatures.Select(SaveFinalQuoteHandler.MapSignature).ToArray(),
            milestones.Select(FinalQuoteText.MapMilestone).ToArray(), quote.Folio, quote.EstimatedDeliveryAt));
    }
}

public sealed class SignFinalQuoteHandler : ICommandHandler<SignFinalQuoteCommand, FinalQuoteDto>
{
    private readonly IFinalQuotesRepository _repository;
    private readonly ICurrentUserService _currentUser;
    private readonly IEmailQueue _emailQueue;
    private readonly IAppSettingsService _settings;
    private readonly IAuditLogger _auditLogger;
    private readonly IConfiguration _configuration;
    private readonly IProjectStatusAutomation _automation;

    public SignFinalQuoteHandler(IFinalQuotesRepository repository, ICurrentUserService currentUser, IEmailQueue emailQueue, IAppSettingsService settings, IAuditLogger auditLogger, IConfiguration configuration, IProjectStatusAutomation automation)
    {
        _repository = repository;
        _currentUser = currentUser;
        _emailQueue = emailQueue;
        _settings = settings;
        _auditLogger = auditLogger;
        _configuration = configuration;
        _automation = automation;
    }

    public async Task<Result<FinalQuoteDto>> Handle(SignFinalQuoteCommand command, CancellationToken cancellationToken)
    {
        var quote = await _repository.FindFinalQuoteAsync(command.QuoteId, cancellationToken);
        if (quote is null) return Result.Failure<FinalQuoteDto>(FinalQuotesError.QuoteNotFound);
        var signatures = await _repository.GetSignaturesAsync(quote.Id, cancellationToken);
        if (signatures.All(s => s.SignerType != "client")) return Result.Failure<FinalQuoteDto>(FinalQuotesError.ClientSignatureRequired);
        if (signatures.Any(s => s.SignerType == "gelyx")) return Result.Failure<FinalQuoteDto>(FinalQuotesError.AlreadySignedByGelyx);

        var signerName = _currentUser.UserName;
        if (string.IsNullOrWhiteSpace(signerName) || Guid.TryParse(signerName, out _)) signerName = "GELYX Labs";

        var gelyxHash = quote.DocumentHash ?? FinalQuoteText.DocumentHash(quote);
        var gelyxSignedAt = DateTimeOffset.UtcNow;
        var signature = new QuoteSignature
        {
            FinalQuoteId = quote.Id,
            SignerType = "gelyx",
            SignerName = signerName,
            Ip = command.Ip,
            UserAgent = command.UserAgent,
            SignedAt = gelyxSignedAt,
            DocumentHash = gelyxHash,
            DocumentSnapshot = FinalQuoteText.Snapshot(quote, "gelyx", signerName, null, gelyxSignedAt, gelyxHash)
        };
        await _repository.AddSignatureAsync(signature, cancellationToken);
        quote.Status = FinalQuoteStatuses.SignedBoth;
        await _repository.SaveChangesAsync(cancellationToken);
        await _auditLogger.LogAsync("final_quote.signed_gelyx", "final_quote", quote.Id.ToString(),
            new Dictionary<string, object?> { ["quoteId"] = quote.Id, ["userId"] = _currentUser.UserId }, cancellationToken);

        var project = await _repository.FindProjectAsync(quote.ClientProjectId, cancellationToken);
        var lead = project?.LeadId is null ? null : await _repository.FindLeadAsync(project.LeadId.Value, cancellationToken);
        if (lead is not null)
        {
            lead.Status = "closed";
            await _repository.SaveChangesAsync(cancellationToken);
        }
        await _automation.AdvanceAsync(quote.ClientProjectId, "quote_signed", cancellationToken);
        if (lead is not null && !string.IsNullOrWhiteSpace(lead.Email))
        {
            var bankLines = await FinalQuoteText.BankLinesAsync(_settings, cancellationToken);
            var bankHtml = bankLines.Count == 0
                ? "<p>Te compartiremos los datos de transferencia en breve.</p>"
                : "<ul>" + string.Concat(bankLines.Select(l => $"<li>{System.Net.WebUtility.HtmlEncode(l)}</li>")) + "</ul>";
            var receiptUrl = $"{(_configuration["Web:PublicBaseUrl"] ?? "https://gelyxs-labs.vercel.app").TrimEnd('/')}/firma/{quote.Token}";
            var html = EmailLayout.Wrap(
                "¡Cotización firmada por ambas partes!",
                $"""
                <p>Gracias, {System.Net.WebUtility.HtmlEncode(lead.Name)}. El acuerdo quedó cerrado.</p>
                <p><strong>Anticipo a transferir:</strong> ${FinalQuoteText.Money(quote.DepositAmount)} MXN</p>
                {bankHtml}
                <p>Cuando hagas la transferencia, registra tu comprobante con el botón.</p>
                """,
                "Registrar comprobante", receiptUrl);
            await _emailQueue.EnqueueAsync(new EmailMessage(lead.Email, "Datos de transferencia - GELYX Labs", html, "es"), cancellationToken);
        }

        var milestones = await _repository.GetMilestonesByQuoteAsync(quote.Id, cancellationToken);
        return Result.Success(new FinalQuoteDto(quote.Id, quote.ClientProjectId, quote.Version, quote.Status, quote.ItemsJson,
            quote.Subtotal, quote.Tax, quote.Total, quote.DepositAmount, quote.Conditions, quote.DocumentHash,
            quote.CreatedAt, quote.SentAt, (await _repository.GetSignaturesAsync(quote.Id, cancellationToken)).Select(SaveFinalQuoteHandler.MapSignature).ToArray(),
            milestones.Select(FinalQuoteText.MapMilestone).ToArray(), quote.Folio, quote.EstimatedDeliveryAt));
    }
}

public sealed class GetFinalQuotesHandler : IQueryHandler<GetFinalQuotesQuery, IReadOnlyList<FinalQuoteDto>>
{
    private readonly IFinalQuotesRepository _repository;

    public GetFinalQuotesHandler(IFinalQuotesRepository repository) => _repository = repository;

    public async Task<Result<IReadOnlyList<FinalQuoteDto>>> Handle(GetFinalQuotesQuery query, CancellationToken cancellationToken)
    {
        var quotes = await _repository.GetFinalQuotesAsync(query.ClientProjectId, cancellationToken);
        var result = new List<FinalQuoteDto>();
        foreach (var quote in quotes)
        {
            var signatures = await _repository.GetSignaturesAsync(quote.Id, cancellationToken);
            var milestones = await _repository.GetMilestonesByQuoteAsync(quote.Id, cancellationToken);
            result.Add(new FinalQuoteDto(quote.Id, quote.ClientProjectId, quote.Version, quote.Status, quote.ItemsJson,
                quote.Subtotal, quote.Tax, quote.Total, quote.DepositAmount, quote.Conditions, quote.DocumentHash,
                quote.CreatedAt, quote.SentAt, signatures.Select(SaveFinalQuoteHandler.MapSignature).ToArray(),
                milestones.Select(FinalQuoteText.MapMilestone).ToArray(), quote.Folio, quote.EstimatedDeliveryAt));
        }
        return Result.Success<IReadOnlyList<FinalQuoteDto>>(result);
    }
}

public sealed class GetPublicQuoteHandler : IQueryHandler<GetPublicQuoteQuery, PublicQuoteDto>
{
    private readonly IFinalQuotesRepository _repository;
    private readonly IAppSettingsService _settings;

    public GetPublicQuoteHandler(IFinalQuotesRepository repository, IAppSettingsService settings)
    {
        _repository = repository;
        _settings = settings;
    }

    public async Task<Result<PublicQuoteDto>> Handle(GetPublicQuoteQuery query, CancellationToken cancellationToken)
    {
        var quote = await _repository.FindFinalQuoteByTokenAsync(query.Token, cancellationToken);
        if (quote is null) return Result.Failure<PublicQuoteDto>(FinalQuotesError.QuoteNotFound);
        if (FinalQuoteText.IsTokenExpired(quote, DateTimeOffset.UtcNow)) return Result.Failure<PublicQuoteDto>(FinalQuotesError.TokenExpired);
        var project = await _repository.FindProjectAsync(quote.ClientProjectId, cancellationToken);
        var signatures = await _repository.GetSignaturesAsync(quote.Id, cancellationToken);
        var milestones = await _repository.GetMilestonesByQuoteAsync(quote.Id, cancellationToken);
        var bankLines = quote.Status == FinalQuoteStatuses.SignedBoth
            ? await FinalQuoteText.BankLinesAsync(_settings, cancellationToken)
            : [];
        return Result.Success(new PublicQuoteDto(
            project?.Name ?? "Proyecto",
            quote.Status,
            quote.ItemsJson,
            quote.Subtotal,
            quote.Tax,
            quote.Total,
            quote.DepositAmount,
            quote.Conditions,
            quote.DocumentHash,
            signatures.Select(SaveFinalQuoteHandler.MapSignature).ToArray(),
            quote.Status == FinalQuoteStatuses.Sent,
            quote.Status == FinalQuoteStatuses.SignedBoth,
            bankLines,
            milestones.Select(FinalQuoteText.MapMilestone).ToArray(),
            quote.Status == FinalQuoteStatuses.Sent,
            quote.RejectionReason,
            quote.EstimatedDeliveryAt));
    }
}

public sealed class GetPublicContractHandler(IFinalQuotesRepository repository, IAppSettingsService settings, IConfiguration configuration)
    : IQueryHandler<GetPublicContractQuery, PublicContractDto>
{
    private const string PublicWhatsapp = "+52 56 6507 6883";

    public async Task<Result<PublicContractDto>> Handle(GetPublicContractQuery query, CancellationToken cancellationToken)
    {
        var quote = await repository.FindFinalQuoteByTokenAsync(query.Token, cancellationToken);
        if (quote is null) return Result.Failure<PublicContractDto>(FinalQuotesError.QuoteNotFound);
        if (FinalQuoteText.IsTokenExpired(quote, DateTimeOffset.UtcNow)) return Result.Failure<PublicContractDto>(FinalQuotesError.TokenExpired);
        var project = await repository.FindProjectAsync(quote.ClientProjectId, cancellationToken);
        var lead = project?.LeadId is null ? null : await repository.FindLeadAsync(project.LeadId.Value, cancellationToken);
        var leadQuote = lead is null ? null : QuoteTemplateBuilder.ParseQuote(lead.QuoteJson);
        var milestones = await repository.GetMilestonesByQuoteAsync(quote.Id, cancellationToken);
        var signatures = await repository.GetSignaturesAsync(quote.Id, cancellationToken);
        var clientRfc = signatures.FirstOrDefault(s => s.SignerType == "client")?.SignerRfc;
        var bankLines = await FinalQuoteText.BankLinesAsync(settings, cancellationToken);
        var data = new ContractData(
            Quote: quote,
            Milestones: milestones,
            LeadQuote: leadQuote,
            ClientName: lead?.Name ?? project?.Name ?? "Cliente",
            ClientRfc: clientRfc,
            ClientCompany: lead?.Company,
            ClientEmail: lead?.Email,
            SupportPlanName: leadQuote?.SupportPlanName ?? project?.SupportPlanName,
            AnnualSupport: leadQuote?.AnnualSupport ?? false,
            CompanyRfc: null,
            ContactEmail: ContractText.CompanyEmail,
            GeneratedAt: DateTimeOffset.UtcNow,
            BankLines: bankLines,
            PrivacyUrl: $"{((configuration["Web:PublicBaseUrl"] ?? "https://gelyxs-labs.vercel.app")).TrimEnd('/')}/privacidad",
            ContactWhatsapp: PublicWhatsapp);
        return Result.Success(new PublicContractDto(ContractText.Build(data)));
    }
}

public sealed class SignClientQuoteHandler : ICommandHandler<SignClientQuoteCommand, PublicQuoteDto>
{
    private readonly IFinalQuotesRepository _repository;
    private readonly IEmailQueue _emailQueue;
    private readonly IAuditLogger _auditLogger;
    private readonly INotificationService _notificationService;

    public SignClientQuoteHandler(IFinalQuotesRepository repository, IEmailQueue emailQueue, IAuditLogger auditLogger, INotificationService notificationService)
    {
        _repository = repository;
        _emailQueue = emailQueue;
        _auditLogger = auditLogger;
        _notificationService = notificationService;
    }

    public async Task<Result<PublicQuoteDto>> Handle(SignClientQuoteCommand command, CancellationToken cancellationToken)
    {
        var quote = await _repository.FindFinalQuoteByTokenAsync(command.Token, cancellationToken);
        if (quote is null) return Result.Failure<PublicQuoteDto>(FinalQuotesError.QuoteNotFound);
        if (FinalQuoteText.IsTokenExpired(quote, DateTimeOffset.UtcNow)) return Result.Failure<PublicQuoteDto>(FinalQuotesError.TokenExpired);
        if (quote.Status == FinalQuoteStatuses.Draft) return Result.Failure<PublicQuoteDto>(FinalQuotesError.NotSent);
        var signatures = await _repository.GetSignaturesAsync(quote.Id, cancellationToken);
        if (signatures.Any(s => s.SignerType == "client")) return Result.Failure<PublicQuoteDto>(FinalQuotesError.AlreadySignedByClient);
        if (string.IsNullOrWhiteSpace(command.Name) || string.IsNullOrWhiteSpace(command.Rfc))
            return Result.Failure<PublicQuoteDto>(new Error("invalid_signature_data", "Name and RFC are required to sign."));
        if (!FinalQuoteText.IsValidRfc(command.Rfc)) return Result.Failure<PublicQuoteDto>(FinalQuotesError.InvalidRfc);

        var otpNow = DateTimeOffset.UtcNow;
        if (string.IsNullOrWhiteSpace(quote.OtpHash)) return Result.Failure<PublicQuoteDto>(FinalQuotesError.OtpRequired);
        if (SignatureOtp.IsExpired(quote, otpNow)) return Result.Failure<PublicQuoteDto>(FinalQuotesError.OtpExpired);
        if (quote.OtpAttempts >= SignatureOtp.MaxAttempts) return Result.Failure<PublicQuoteDto>(FinalQuotesError.OtpTooManyAttempts);
        if (!SignatureOtp.IsValid(quote, command.Code, otpNow))
        {
            quote.OtpAttempts++;
            await _repository.SaveChangesAsync(cancellationToken);
            return Result.Failure<PublicQuoteDto>(FinalQuotesError.OtpInvalid);
        }
        // One-time use
        quote.OtpHash = null;
        quote.OtpExpiresAt = null;

        var project = await _repository.FindProjectAsync(quote.ClientProjectId, cancellationToken);
        var lead = project?.LeadId is null ? null : await _repository.FindLeadAsync(project.LeadId.Value, cancellationToken);
        var clientHash = quote.DocumentHash ?? FinalQuoteText.DocumentHash(quote);
        var clientSignedAt = DateTimeOffset.UtcNow;
        await _repository.AddSignatureAsync(new QuoteSignature
        {
            FinalQuoteId = quote.Id,
            SignerType = "client",
            SignerName = command.Name.Trim(),
            SignerRfc = command.Rfc.Trim().ToUpperInvariant(),
            SignerEmail = command.Email?.Trim() ?? lead?.Email,
            SignerPosition = command.Position?.Trim(),
            Ip = command.Ip,
            UserAgent = command.UserAgent,
            SignedAt = clientSignedAt,
            DocumentHash = clientHash,
            DocumentSnapshot = FinalQuoteText.Snapshot(quote, "client", command.Name.Trim(), command.Rfc.Trim().ToUpperInvariant(), clientSignedAt, clientHash)
        }, cancellationToken);
        quote.Status = FinalQuoteStatuses.SignedByClient;
        await _repository.SaveChangesAsync(cancellationToken);
        await _auditLogger.LogAsync("final_quote.signed_client", "final_quote", quote.Id.ToString(),
            new Dictionary<string, object?> { ["quoteId"] = quote.Id }, cancellationToken);

        await _notificationService.NotifyAsync(new NotificationRequest(
            "quote.client-signed",
            new Dictionary<string, object?> { ["project"] = project?.Name ?? "Proyecto" },
            "/dashboard/client-projects",
            "client-projects.read"), cancellationToken);

        var notifyTo = lead?.Email;
        if (!string.IsNullOrWhiteSpace(notifyTo))
        {
            await _emailQueue.EnqueueAsync(new EmailMessage(notifyTo,
                "El cliente firmó la cotización - GELYX Labs",
                EmailLayout.Wrap("Firma del cliente recibida",
                    $"<p>{System.Net.WebUtility.HtmlEncode(command.Name.Trim())} (RFC {System.Net.WebUtility.HtmlEncode(command.Rfc.Trim().ToUpperInvariant())}) firmó la cotización de {System.Net.WebUtility.HtmlEncode(project?.Name ?? "proyecto")}.</p><p>Ya puedes firmar por parte de GELYX Labs en el panel de administración.</p>"),
                "es"), cancellationToken);
        }

        var bankLines = await FinalQuoteText.BankLinesAsync(SubstituteSettings.Instance, cancellationToken);
        var milestones = await _repository.GetMilestonesByQuoteAsync(quote.Id, cancellationToken);
        return Result.Success(new PublicQuoteDto(project?.Name ?? "Proyecto", quote.Status, quote.ItemsJson, quote.Subtotal, quote.Tax,
            quote.Total, quote.DepositAmount, quote.Conditions, quote.DocumentHash,
            (await _repository.GetSignaturesAsync(quote.Id, cancellationToken)).Select(SaveFinalQuoteHandler.MapSignature).ToArray(),
            false, false, bankLines, milestones.Select(FinalQuoteText.MapMilestone).ToArray(), EstimatedDeliveryAt: quote.EstimatedDeliveryAt));
    }
}

/// <summary>Placeholder settings used only to keep the public DTO shape after signing.</summary>
internal sealed class SubstituteSettings : IAppSettingsService
{
    public static readonly SubstituteSettings Instance = new();
    public Task<IReadOnlyList<AppSettingValue>> GetAllAsync(CancellationToken cancellationToken = default) => Task.FromResult<IReadOnlyList<AppSettingValue>>([]);
    public Task<AppSettingValue?> GetAsync(string key, CancellationToken cancellationToken = default) => Task.FromResult<AppSettingValue?>(null);
    public Task<bool> GetBooleanAsync(string key, bool fallback, CancellationToken cancellationToken = default) => Task.FromResult(fallback);
    public Task<AppSettingValue> UpdateAsync(string key, string value, string type, CancellationToken cancellationToken = default) => throw new NotSupportedException();
}

public sealed class RegisterReceiptHandler : ICommandHandler<RegisterReceiptCommand, ReceiptDto>
{
    private readonly IFinalQuotesRepository _repository;
    private readonly IEmailQueue _emailQueue;
    private readonly IConfiguration _configuration;
    private readonly INotificationService _notificationService;

    public RegisterReceiptHandler(IFinalQuotesRepository repository, IEmailQueue emailQueue, IConfiguration configuration, INotificationService notificationService)
    {
        _repository = repository;
        _emailQueue = emailQueue;
        _configuration = configuration;
        _notificationService = notificationService;
    }

    public async Task<Result<ReceiptDto>> Handle(RegisterReceiptCommand command, CancellationToken cancellationToken)
    {
        var quote = await _repository.FindFinalQuoteByTokenAsync(command.Token, cancellationToken);
        if (quote is null) return Result.Failure<ReceiptDto>(FinalQuotesError.QuoteNotFound);
        if (FinalQuoteText.IsTokenExpired(quote, DateTimeOffset.UtcNow)) return Result.Failure<ReceiptDto>(FinalQuotesError.TokenExpired);
        if (quote.Status != FinalQuoteStatuses.SignedBoth)
            return Result.Failure<ReceiptDto>(FinalQuotesError.NotSigned);

        if (command.Amount <= 0) return Result.Failure<ReceiptDto>(FinalQuotesError.InvalidAmount);

        PaymentMilestone? milestone = null;
        if (command.MilestoneId is not null)
        {
            milestone = await _repository.FindMilestoneAsync(command.MilestoneId.Value, cancellationToken);
            if (milestone is null || milestone.ClientProjectId != quote.ClientProjectId ||
                (milestone.FinalQuoteId is not null && milestone.FinalQuoteId != quote.Id))
                return Result.Failure<ReceiptDto>(FinalQuotesError.MilestoneNotFound);
            if (milestone.Status is "paid" or "waived")
                return Result.Failure<ReceiptDto>(FinalQuotesError.InvalidStatus);
            milestone.Status = "submitted";
        }

        var receipt = new PaymentReceipt
        {
            ClientProjectId = quote.ClientProjectId,
            FinalQuoteId = quote.Id,
            MilestoneId = milestone?.Id,
            Amount = Math.Round(command.Amount, 2),
            Reference = command.Reference?.Trim(),
            Link = command.Link?.Trim()
        };
        await _repository.AddReceiptAsync(receipt, cancellationToken);
        await _repository.SaveChangesAsync(cancellationToken);

        await _notificationService.NotifyAsync(new NotificationRequest(
            "receipt.registered",
            new Dictionary<string, object?> { ["amount"] = FinalQuoteText.Money(receipt.Amount) },
            "/dashboard/client-projects",
            "client-projects.read"), cancellationToken);

        var notifyTo = _configuration["Leads:NotifyEmail"];
        if (!string.IsNullOrWhiteSpace(notifyTo))
        {
            var html = EmailLayout.Wrap(
                "Comprobante de pago recibido",
                $"""
                <p><strong>Monto:</strong> ${FinalQuoteText.Money(receipt.Amount)} MXN</p>
                <p><strong>Referencia:</strong> {System.Net.WebUtility.HtmlEncode(receipt.Reference ?? "-")}</p>
                <p><strong>Comprobante:</strong> {System.Net.WebUtility.HtmlEncode(receipt.Link ?? "Enviado por correo electrónico")}</p>
                """);
            await _emailQueue.EnqueueAsync(new EmailMessage(notifyTo, "Comprobante de pago recibido - GELYX Labs", html, "es"), cancellationToken);
        }

        return Result.Success(new ReceiptDto(receipt.Id, receipt.ClientProjectId, receipt.FinalQuoteId, receipt.MilestoneId, receipt.Amount, receipt.Reference, receipt.Link, receipt.Status, receipt.ReceivedAt, receipt.VerifiedAt));
    }
}

public sealed class GetReceiptsHandler : IQueryHandler<GetReceiptsQuery, IReadOnlyList<ReceiptDto>>
{
    private readonly IFinalQuotesRepository _repository;

    public GetReceiptsHandler(IFinalQuotesRepository repository) => _repository = repository;

    public async Task<Result<IReadOnlyList<ReceiptDto>>> Handle(GetReceiptsQuery query, CancellationToken cancellationToken)
    {
        var receipts = await _repository.GetReceiptsAsync(query.ClientProjectId, cancellationToken);
        return Result.Success<IReadOnlyList<ReceiptDto>>(receipts.Select(r =>
            new ReceiptDto(r.Id, r.ClientProjectId, r.FinalQuoteId, r.MilestoneId, r.Amount, r.Reference, r.Link, r.Status, r.ReceivedAt, r.VerifiedAt)).ToArray());
    }
}

public sealed class VerifyReceiptHandler : ICommandHandler<VerifyReceiptCommand, ReceiptDto>
{
    private readonly IFinalQuotesRepository _repository;
    private readonly IAuditLogger _auditLogger;
    private readonly IEmailQueue _emailQueue;
    private readonly IProjectStatusAutomation _automation;

    public VerifyReceiptHandler(IFinalQuotesRepository repository, IAuditLogger auditLogger, IEmailQueue emailQueue, IProjectStatusAutomation automation)
    {
        _repository = repository;
        _auditLogger = auditLogger;
        _emailQueue = emailQueue;
        _automation = automation;
    }

    public async Task<Result<ReceiptDto>> Handle(VerifyReceiptCommand command, CancellationToken cancellationToken)
    {
        if (command.Status is not ("verified" or "rejected")) return Result.Failure<ReceiptDto>(FinalQuotesError.InvalidStatus);
        var receipt = await _repository.FindReceiptAsync(command.Id, cancellationToken);
        if (receipt is null) return Result.Failure<ReceiptDto>(FinalQuotesError.ReceiptNotFound);
        receipt.Status = command.Status;
        receipt.VerifiedAt = DateTimeOffset.UtcNow;
        if (command.Status == "verified")
        {
            if (receipt.MilestoneId is not null)
            {
                var milestone = await _repository.FindMilestoneAsync(receipt.MilestoneId.Value, cancellationToken);
                if (milestone is not null)
                {
                    milestone.Status = "paid";
                    milestone.PaidAt = DateTimeOffset.UtcNow;
                }
            }
        }
        else if (command.Status == "rejected" && receipt.MilestoneId is not null)
        {
            var milestone = await _repository.FindMilestoneAsync(receipt.MilestoneId.Value, cancellationToken);
            if (milestone is not null && milestone.Status == "submitted")
                milestone.Status = "due";
        }
        await _repository.SaveChangesAsync(cancellationToken);
        await _auditLogger.LogAsync("payment_receipt.reviewed", "payment_receipt", receipt.Id.ToString(),
            new Dictionary<string, object?> { ["receiptId"] = receipt.Id, ["status"] = receipt.Status }, cancellationToken);
        if (command.Status == "verified")
            await _automation.AdvanceAsync(receipt.ClientProjectId, "receipt_verified", cancellationToken);

        var receiptProject = await _repository.FindProjectAsync(receipt.ClientProjectId, cancellationToken);
        var lead = receiptProject?.LeadId is null ? null : await _repository.FindLeadAsync(receiptProject.LeadId.Value, cancellationToken);
        if (lead is not null)
        {
            lead.Status = "closed";
            await _repository.SaveChangesAsync(cancellationToken);
        }
        if (lead is not null && !string.IsNullOrWhiteSpace(lead.Email))
        {
            var message = command.Status == "verified"
                ? "<p>Tu comprobante de pago fue verificado. ¡Gracias! Daremos seguimiento a tu proyecto.</p>"
                : "<p>Tu comprobante fue rechazado. Revisa los datos de la transferencia o contáctanos respondiendo este correo.</p>";
            await _emailQueue.EnqueueAsync(new EmailMessage(lead.Email,
                command.Status == "verified" ? "Comprobante verificado - GELYX Labs" : "Comprobante rechazado - GELYX Labs",
                EmailLayout.Wrap(command.Status == "verified" ? "Comprobante verificado" : "Comprobante rechazado", message),
                "es"), cancellationToken);
        }
        return Result.Success(new ReceiptDto(receipt.Id, receipt.ClientProjectId, receipt.FinalQuoteId, receipt.MilestoneId, receipt.Amount, receipt.Reference, receipt.Link, receipt.Status, receipt.ReceivedAt, receipt.VerifiedAt));
    }
}

public sealed class GetQuoteSignatureDocumentHandler : IQueryHandler<GetQuoteSignatureDocumentQuery, string>
{
    private readonly IFinalQuotesRepository _repository;

    public GetQuoteSignatureDocumentHandler(IFinalQuotesRepository repository) => _repository = repository;

    public async Task<Result<string>> Handle(GetQuoteSignatureDocumentQuery query, CancellationToken cancellationToken)
    {
        var signature = await _repository.FindSignatureAsync(query.Id, cancellationToken);
        if (signature is null || string.IsNullOrWhiteSpace(signature.DocumentSnapshot))
            return Result.Failure<string>(new Error("signature_document_not_found", "The signed document was not found."));
        return Result.Success(signature.DocumentSnapshot);
    }
}

public sealed class RejectFinalQuoteHandler : ICommandHandler<RejectFinalQuoteCommand, PublicQuoteDto>
{
    private readonly IFinalQuotesRepository _repository;
    private readonly IEmailQueue _emailQueue;
    private readonly IAuditLogger _auditLogger;

    public RejectFinalQuoteHandler(IFinalQuotesRepository repository, IEmailQueue emailQueue, IAuditLogger auditLogger)
    {
        _repository = repository;
        _emailQueue = emailQueue;
        _auditLogger = auditLogger;
    }

    public async Task<Result<PublicQuoteDto>> Handle(RejectFinalQuoteCommand command, CancellationToken cancellationToken)
    {
        var quote = await _repository.FindFinalQuoteByTokenAsync(command.Token, cancellationToken);
        if (quote is null) return Result.Failure<PublicQuoteDto>(FinalQuotesError.QuoteNotFound);
        if (FinalQuoteText.IsTokenExpired(quote, DateTimeOffset.UtcNow)) return Result.Failure<PublicQuoteDto>(FinalQuotesError.TokenExpired);
        if (quote.Status != FinalQuoteStatuses.Sent)
            return Result.Failure<PublicQuoteDto>(new Error("final_quote_not_rejectable", "This quote can no longer be rejected."));
        var reason = command.Reason?.Trim();
        if (string.IsNullOrWhiteSpace(reason) || reason.Length < 5)
            return Result.Failure<PublicQuoteDto>(new Error("rejection_reason_required", "Please write the reason (at least 5 characters)."));

        quote.Status = "rejected";
        quote.RejectionReason = reason;
        quote.RejectedAt = DateTimeOffset.UtcNow;
        await _repository.SaveChangesAsync(cancellationToken);
        await _auditLogger.LogAsync("final_quote.rejected", "final_quote", quote.Id.ToString(),
            new Dictionary<string, object?> { ["quoteId"] = quote.Id }, cancellationToken);

        var project = await _repository.FindProjectAsync(quote.ClientProjectId, cancellationToken);
        var lead = project?.LeadId is null ? null : await _repository.FindLeadAsync(project.LeadId.Value, cancellationToken);
        if (lead is not null && !string.IsNullOrWhiteSpace(lead.Email))
        {
            await _emailQueue.EnqueueAsync(new EmailMessage(lead.Email, "Cotización rechazada - GELYX Labs",
                EmailLayout.Wrap("Cotización rechazada",
                    $"<p>Recibimos tu rechazo de la cotización de {System.Net.WebUtility.HtmlEncode(project?.Name ?? "proyecto")}.</p><p><strong>Motivo:</strong> {System.Net.WebUtility.HtmlEncode(reason)}</p><p>Te contactaremos para ajustar la propuesta.</p>"),
                "es"), cancellationToken);
        }

        var signatures = await _repository.GetSignaturesAsync(quote.Id, cancellationToken);
        var milestones = await _repository.GetMilestonesByQuoteAsync(quote.Id, cancellationToken);
        return Result.Success(new PublicQuoteDto(project?.Name ?? "Proyecto", quote.Status, quote.ItemsJson, quote.Subtotal, quote.Tax,
            quote.Total, quote.DepositAmount, quote.Conditions, quote.DocumentHash,
            signatures.Select(SaveFinalQuoteHandler.MapSignature).ToArray(),
            false, false, [], milestones.Select(FinalQuoteText.MapMilestone).ToArray(), false, quote.RejectionReason, quote.EstimatedDeliveryAt));
    }
}

public sealed class SendQuoteOtpHandler : ICommandHandler<SendQuoteOtpCommand, bool>
{
    private readonly IFinalQuotesRepository _repository;
    private readonly IEmailQueue _emailQueue;

    public SendQuoteOtpHandler(IFinalQuotesRepository repository, IEmailQueue emailQueue)
    {
        _repository = repository;
        _emailQueue = emailQueue;
    }

    public async Task<Result<bool>> Handle(SendQuoteOtpCommand command, CancellationToken cancellationToken)
    {
        var quote = await _repository.FindFinalQuoteByTokenAsync(command.Token, cancellationToken);
        if (quote is null) return Result.Failure<bool>(FinalQuotesError.QuoteNotFound);
        if (FinalQuoteText.IsTokenExpired(quote, DateTimeOffset.UtcNow)) return Result.Failure<bool>(FinalQuotesError.TokenExpired);
        if (quote.Status != FinalQuoteStatuses.Sent) return Result.Failure<bool>(new Error("final_quote_not_signable", "This quote is not waiting for a signature."));

        var project = await _repository.FindProjectAsync(quote.ClientProjectId, cancellationToken);
        var lead = project?.LeadId is null ? null : await _repository.FindLeadAsync(project.LeadId.Value, cancellationToken);
        if (lead is null || string.IsNullOrWhiteSpace(lead.Email))
            return Result.Failure<bool>(new Error("signer_email_required", "There is no email address to send the code to."));

        var code = SignatureOtp.Generate();
        quote.OtpHash = SignatureOtp.Hash(quote.Id, code);
        quote.OtpExpiresAt = DateTimeOffset.UtcNow.Add(SignatureOtp.Lifetime);
        quote.OtpAttempts = 0;
        await _repository.SaveChangesAsync(cancellationToken);

        var html = EmailLayout.Wrap(
            "Tu código de firma",
            $"""
            <p>Usa este código para firmar tu cotización (válido 10 minutos):</p>
            <p style="font-size:28px;font-weight:700;letter-spacing:6px">{code}</p>
            <p>Si no solicitaste este código, ignora este correo.</p>
            """);
        await _emailQueue.EnqueueAsync(new EmailMessage(lead.Email, $"Código de firma {code} - GELYX Labs", html, "es"), cancellationToken);
        return Result.Success(true);
    }
}

public sealed class GetMilestonesHandler : IQueryHandler<GetMilestonesQuery, IReadOnlyList<PaymentMilestoneDto>>
{
    private readonly IFinalQuotesRepository _repository;

    public GetMilestonesHandler(IFinalQuotesRepository repository) => _repository = repository;

    public async Task<Result<IReadOnlyList<PaymentMilestoneDto>>> Handle(GetMilestonesQuery query, CancellationToken cancellationToken)
    {
        var milestones = await _repository.GetMilestonesAsync(query.ClientProjectId, cancellationToken);
        return Result.Success<IReadOnlyList<PaymentMilestoneDto>>(milestones.Select(FinalQuoteText.MapMilestone).ToArray());
    }
}

public sealed class UpdateMilestoneStatusHandler : ICommandHandler<UpdateMilestoneStatusCommand, PaymentMilestoneDto>
{
    private readonly IFinalQuotesRepository _repository;
    private readonly IProjectStatusAutomation _automation;
    private readonly IAuditLogger _auditLogger;

    public UpdateMilestoneStatusHandler(IFinalQuotesRepository repository, IProjectStatusAutomation automation, IAuditLogger auditLogger)
    {
        _repository = repository;
        _automation = automation;
        _auditLogger = auditLogger;
    }

    public async Task<Result<PaymentMilestoneDto>> Handle(UpdateMilestoneStatusCommand command, CancellationToken cancellationToken)
    {
        if (command.Status is not ("pending" or "due" or "submitted" or "paid" or "waived" or "overdue"))
            return Result.Failure<PaymentMilestoneDto>(FinalQuotesError.InvalidStatus);
        var milestone = await _repository.FindMilestoneAsync(command.Id, cancellationToken);
        if (milestone is null) return Result.Failure<PaymentMilestoneDto>(FinalQuotesError.MilestoneNotFound);
        milestone.Status = command.Status;
        milestone.WaivedReason = command.Status == "waived" ? command.Reason?.Trim() : null;
        milestone.PaidAt = command.Status == "paid" ? DateTimeOffset.UtcNow : null;
        await _repository.SaveChangesAsync(cancellationToken);
        await _auditLogger.LogAsync("payment_milestone.updated", "payment_milestone", milestone.Id.ToString(),
            new Dictionary<string, object?> { ["milestoneId"] = milestone.Id, ["status"] = milestone.Status }, cancellationToken);
        if (command.Status == "paid")
            await _automation.AdvanceAsync(milestone.ClientProjectId, "milestone_paid", cancellationToken);
        return Result.Success(FinalQuoteText.MapMilestone(milestone));
    }
}
