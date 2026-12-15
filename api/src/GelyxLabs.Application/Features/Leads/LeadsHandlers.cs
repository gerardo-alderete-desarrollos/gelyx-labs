namespace GelyxLabs.Application.Features.Leads;

using GelyxLabs.Application.Abstractions.Audit;
using GelyxLabs.Application.Abstractions.Cqrs;
using GelyxLabs.Application.Abstractions.Email;
using GelyxLabs.Application.Features.Catalog;
using GelyxLabs.Application.Features.Notifications;
using GelyxLabs.Domain.Common;
using GelyxLabs.Domain.Entities;
using Microsoft.Extensions.Configuration;

public sealed class CreateLeadHandler : ICommandHandler<CreateLeadCommand, LeadDto>
{
    private readonly ILeadsRepository _repository;
    private readonly IAuditLogger _auditLogger;
    private readonly IEmailQueue _emailQueue;
    private readonly IConfiguration _configuration;
    private readonly ICatalogRepository _catalogRepository;
    private readonly INotificationService _notificationService;
    public CreateLeadHandler(ILeadsRepository repository, IAuditLogger auditLogger, IEmailQueue emailQueue, IConfiguration configuration, ICatalogRepository catalogRepository, INotificationService notificationService)
    {
        _repository = repository;
        _auditLogger = auditLogger;
        _emailQueue = emailQueue;
        _configuration = configuration;
        _catalogRepository = catalogRepository;
        _notificationService = notificationService;
    }
    public async Task<Result<LeadDto>> Handle(CreateLeadCommand command, CancellationToken cancellationToken)
    {
        // Prices always come from the server catalog, never from the client payload.
        var normalizedQuote = command.Quote is null
            ? null
            : QuoteCatalog.Normalize(command.Quote, await _catalogRepository.GetActiveAsync(cancellationToken));
        var lead = new Lead
        {
            Name = command.Name.Trim(),
            Email = command.Email.Trim(),
            Phone = command.Phone?.Trim(),
            Company = command.Company?.Trim(),
            Service = command.Service?.Trim(),
            Budget = command.Budget?.Trim(),
            Message = command.Message.Trim(),
            ProjectType = command.ProjectType?.Trim(),
            Timeline = command.Timeline?.Trim(),
            PreferredContact = command.PreferredContact?.Trim(),
            MeetingRequested = command.MeetingRequested,
            MeetingStatus = command.MeetingRequested ? "requested" : null,
            Source = command.Source?.Trim() ?? "landing",
            PrivacyAcceptedAt = command.PrivacyAccepted ? DateTimeOffset.UtcNow : null,
            Status = "new",
            QuoteJson = normalizedQuote is null ? null : System.Text.Json.JsonSerializer.Serialize(normalizedQuote, new System.Text.Json.JsonSerializerOptions(System.Text.Json.JsonSerializerDefaults.Web)),
            QuoteTotal = normalizedQuote?.Subtotal
        };
        var dto = await _repository.AddAsync(lead, cancellationToken);
        await _repository.SaveChangesAsync(cancellationToken);
        await _auditLogger.LogAsync("lead.created", "lead", lead.Id.ToString(), new Dictionary<string, object?> { ["leadId"] = lead.Id, ["email"] = lead.Email, ["projectType"] = lead.ProjectType }, cancellationToken);
        await _repository.AddActivityAsync(new LeadActivity
        {
            LeadId = lead.Id,
            Type = "created",
            Description = $"Solicitud recibida desde la landing ({lead.ProjectType ?? lead.Service ?? "proyecto"})"
        }, cancellationToken);
        await _repository.SaveChangesAsync(cancellationToken);

        await _notificationService.NotifyAsync(new NotificationRequest(
            "lead.created",
            new Dictionary<string, object?> { ["name"] = lead.Name },
            "/dashboard/leads",
            "leads.read"), cancellationToken);

        var notifyTo = _configuration["Leads:NotifyEmail"];
        if (!string.IsNullOrWhiteSpace(notifyTo))
        {
            var subject = $"Nuevo lead: {lead.Name} - {lead.ProjectType ?? lead.Service ?? "cotización"}";
            var meeting = lead.MeetingRequested ? "Sí" : "No";
            var body = EmailLayout.Wrap(
                "Nuevo contacto desde la landing",
                $"""
                <p><strong>Nombre:</strong> {System.Net.WebUtility.HtmlEncode(lead.Name)}</p>
                <p><strong>Correo:</strong> {System.Net.WebUtility.HtmlEncode(lead.Email)}</p>
                <p><strong>Teléfono:</strong> {System.Net.WebUtility.HtmlEncode(lead.Phone ?? "-")}</p>
                <p><strong>Empresa:</strong> {System.Net.WebUtility.HtmlEncode(lead.Company ?? "-")}</p>
                <p><strong>Tipo de proyecto:</strong> {System.Net.WebUtility.HtmlEncode(lead.ProjectType ?? "-")}</p>
                <p><strong>Presupuesto:</strong> {System.Net.WebUtility.HtmlEncode(lead.Budget ?? "-")}</p>
                <p><strong>Timeline:</strong> {System.Net.WebUtility.HtmlEncode(lead.Timeline ?? "-")}</p>
                <p><strong>Contacto preferido:</strong> {System.Net.WebUtility.HtmlEncode(lead.PreferredContact ?? "-")}</p>
                <p><strong>Solicita reunión:</strong> {meeting}</p>
                <p><strong>Mensaje:</strong><br/>{System.Net.WebUtility.HtmlEncode(lead.Message).Replace("\n", "<br/>")}</p>
                """);
            try
            {
                await _emailQueue.EnqueueAsync(new EmailMessage(notifyTo, subject, body, "es"), cancellationToken);
            }
            catch
            {
                // Do not fail lead capture if notification email fails.
            }
        }

        return Result.Success(dto);
    }
}

public sealed class GetLeadsHandler : IQueryHandler<GetLeadsQuery, GelyxLabs.Application.PagedResult<LeadDto>>
{
    private readonly ILeadsRepository _repository;
    public GetLeadsHandler(ILeadsRepository repository) => _repository = repository;
    public async Task<Result<GelyxLabs.Application.PagedResult<LeadDto>>> Handle(GetLeadsQuery query, CancellationToken cancellationToken) =>
        Result.Success(await _repository.GetLeadsAsync(query.Status, query.Search, query.Page, query.PageSize, cancellationToken));
}

public sealed class GetLeadByIdHandler : IQueryHandler<GetLeadByIdQuery, LeadDto>
{
    private readonly ILeadsRepository _repository;
    public GetLeadByIdHandler(ILeadsRepository repository) => _repository = repository;
    public async Task<Result<LeadDto>> Handle(GetLeadByIdQuery query, CancellationToken cancellationToken)
    {
        var lead = await _repository.GetLeadAsync(query.Id, cancellationToken);
        return lead is null ? Result.Failure<LeadDto>(LeadsError.NotFound) : Result.Success(lead);
    }
}

public sealed class UpdateLeadHandler : ICommandHandler<UpdateLeadCommand, LeadDto>
{
    private readonly ILeadsRepository _repository;
    private readonly IAuditLogger _auditLogger;
    public UpdateLeadHandler(ILeadsRepository repository, IAuditLogger auditLogger)
    {
        _repository = repository;
        _auditLogger = auditLogger;
    }
    public async Task<Result<LeadDto>> Handle(UpdateLeadCommand command, CancellationToken cancellationToken)
    {
        var lead = await _repository.FindByIdAsync(command.Id, cancellationToken);
        if (lead is null) return Result.Failure<LeadDto>(LeadsError.NotFound);
        var previousStatus = lead.Status;
        var previousNotes = lead.Notes;
        lead.Status = command.Status;
        lead.Notes = command.Notes;
        if (previousStatus != command.Status)
        {
            await _repository.AddActivityAsync(new LeadActivity { LeadId = lead.Id, Type = "status_changed", Description = $"Estado cambiado de {previousStatus} a {command.Status}" }, cancellationToken);
        }
        if ((previousNotes ?? "") != (command.Notes ?? ""))
        {
            await _repository.AddActivityAsync(new LeadActivity { LeadId = lead.Id, Type = "note", Description = "Nota interna actualizada" }, cancellationToken);
        }
        if (command.MeetingStatus is not null) lead.MeetingStatus = command.MeetingStatus;
        if (command.MeetingAt.HasValue) lead.MeetingAt = command.MeetingAt;
        if (command.Status != "new" && lead.ContactedAt is null) lead.ContactedAt = DateTimeOffset.UtcNow;
        await _repository.SaveChangesAsync(cancellationToken);
        await _auditLogger.LogAsync("lead.updated", "lead", lead.Id.ToString(), new Dictionary<string, object?> { ["leadId"] = lead.Id, ["status"] = lead.Status, ["meetingStatus"] = lead.MeetingStatus }, cancellationToken);
        var dto = await _repository.GetLeadAsync(lead.Id, cancellationToken)
            ?? throw new InvalidOperationException("The updated lead could not be loaded.");
        return Result.Success(dto);
    }
}

public sealed class DeleteLeadHandler : ICommandHandler<DeleteLeadCommand>
{
    private readonly ILeadsRepository _repository;
    private readonly IAuditLogger _auditLogger;
    public DeleteLeadHandler(ILeadsRepository repository, IAuditLogger auditLogger)
    {
        _repository = repository;
        _auditLogger = auditLogger;
    }
    public async Task<Result> Handle(DeleteLeadCommand command, CancellationToken cancellationToken)
    {
        var lead = await _repository.FindByIdAsync(command.Id, cancellationToken);
        if (lead is null) return Result.Failure(LeadsError.NotFound);
        await _repository.DeleteAsync(lead, cancellationToken);
        await _repository.SaveChangesAsync(cancellationToken);
        await _auditLogger.LogAsync("lead.deleted", "lead", command.Id.ToString(), new Dictionary<string, object?> { ["leadId"] = command.Id }, cancellationToken);
        return Result.Success();
    }
}

public sealed class RespondLeadHandler : ICommandHandler<RespondLeadCommand, LeadDto>
{
    private readonly ILeadsRepository _repository;
    private readonly IEmailSender _emailSender;
    private readonly IAuditLogger _auditLogger;
    private readonly GelyxLabs.Application.Abstractions.Messaging.IWhatsAppSender _whatsAppSender;
    public RespondLeadHandler(ILeadsRepository repository, IEmailSender emailSender, IAuditLogger auditLogger,
        GelyxLabs.Application.Abstractions.Messaging.IWhatsAppSender whatsAppSender)
    {
        _repository = repository;
        _emailSender = emailSender;
        _auditLogger = auditLogger;
        _whatsAppSender = whatsAppSender;
    }
    public async Task<Result<LeadDto>> Handle(RespondLeadCommand command, CancellationToken cancellationToken)
    {
        var lead = await _repository.FindByIdAsync(command.Id, cancellationToken);
        if (lead is null) return Result.Failure<LeadDto>(LeadsError.NotFound);
        if (lead.RespondedAt is not null) return Result.Failure<LeadDto>(LeadsError.AlreadyResponded);

        var subject = command.Subject ?? $"Cotización GELYX Labs - {lead.ProjectType ?? lead.Service ?? "desarrollo"}";
        var body = command.Body ?? $"Hola {lead.Name},\n\nGracias por contactarnos. Te compartimos nuestra propuesta.\n\nSaludos,\nGELYX Labs";
        if (command.Channel == "email")
        {
            await _emailSender.SendAsync(new EmailMessage(lead.Email, subject,
                EmailLayout.Wrap(subject, QuoteTemplateBuilder.ToHtml(body)), "es"), cancellationToken);
        }
        else if (command.Channel == "whatsapp" && _whatsAppSender.IsConfigured && !string.IsNullOrWhiteSpace(lead.Phone))
        {
            // When the Cloud API is configured the message is sent by the API;
            // otherwise the admin UI opens wa.me with the same text.
            await _whatsAppSender.SendTextAsync(lead.Phone, $"{subject}\n\n{body}", cancellationToken);
        }

        lead.Status = "responded";
        lead.RespondedAt = DateTimeOffset.UtcNow;
        lead.ResponseChannel = command.Channel;
        lead.ResponseSubject = subject;
        lead.ResponseBody = body;
        if (lead.ContactedAt is null) lead.ContactedAt = DateTimeOffset.UtcNow;
        await _repository.AddActivityAsync(new LeadActivity
        {
            LeadId = lead.Id,
            Type = "responded",
            Description = $"Cotización enviada por {command.Channel}"
        }, cancellationToken);
        await _repository.SaveChangesAsync(cancellationToken);
        await _auditLogger.LogAsync("lead.responded", "lead", lead.Id.ToString(), new Dictionary<string, object?> { ["leadId"] = lead.Id, ["channel"] = command.Channel }, cancellationToken);
        var dto = await _repository.GetLeadAsync(lead.Id, cancellationToken)
            ?? throw new InvalidOperationException("The responded lead could not be loaded.");
        return Result.Success(dto);
    }
}

public sealed class GetQuoteTemplateHandler : IQueryHandler<GetQuoteTemplateQuery, QuoteTemplateDto>
{
    private readonly ILeadsRepository _repository;
    private readonly GelyxLabs.Application.Features.Meetings.IMeetingsRepository _meetingsRepository;
    private readonly GelyxLabs.Application.Abstractions.Settings.IAppSettingsService _settings;
    private readonly IConfiguration _configuration;

    public GetQuoteTemplateHandler(ILeadsRepository repository, GelyxLabs.Application.Features.Meetings.IMeetingsRepository meetingsRepository,
        GelyxLabs.Application.Abstractions.Settings.IAppSettingsService settings, IConfiguration configuration)
    {
        _repository = repository;
        _meetingsRepository = meetingsRepository;
        _settings = settings;
        _configuration = configuration;
    }

    public async Task<Result<QuoteTemplateDto>> Handle(GetQuoteTemplateQuery query, CancellationToken cancellationToken)
    {
        var lead = await _repository.FindByIdAsync(query.Id, cancellationToken);
        if (lead is null) return Result.Failure<QuoteTemplateDto>(LeadsError.NotFound);
        var quote = QuoteTemplateBuilder.ParseQuote(lead.QuoteJson);
        if (quote is null) return Result.Failure<QuoteTemplateDto>(LeadsError.NoQuote);

        var bookingUrl = await EnsureBookingUrlAsync(lead.Id, cancellationToken);
        var texts = await ReadTextsAsync(cancellationToken);
        return Result.Success(QuoteTemplateBuilder.Build(lead.Name, lead.ProjectType, quote, bookingUrl, texts));
    }

    private async Task<QuoteTemplateBuilder.TemplateTexts> ReadTextsAsync(CancellationToken cancellationToken)
    {
        var defaults = QuoteTemplateBuilder.DefaultTexts;
        return new QuoteTemplateBuilder.TemplateTexts(
            await ReadSettingAsync("quote.paymentTerms", defaults.PaymentTerms, cancellationToken),
            await ReadSettingAsync("quote.validityDays", defaults.ValidityDays, cancellationToken),
            await ReadSettingAsync("quote.preliminaryNotice", defaults.PreliminaryNotice, cancellationToken),
            await ReadSettingAsync("quote.meetingHint", defaults.MeetingHint, cancellationToken));
    }

    private async Task<string> ReadSettingAsync(string key, string fallback, CancellationToken cancellationToken)
    {
        var setting = await _settings.GetAsync(key, cancellationToken);
        if (setting is null || string.IsNullOrWhiteSpace(setting.Value) || setting.Value == "null") return fallback;
        var value = setting.Value;
        if (value.Length >= 2 && value.StartsWith('"') && value.EndsWith('"'))
        {
            try { value = System.Text.Json.JsonSerializer.Deserialize<string>(value) ?? fallback; } catch (System.Text.Json.JsonException) { }
        }
        return string.IsNullOrWhiteSpace(value) ? fallback : value;
    }

    /// <summary>Reuses an open booking invitation or creates a new one so the quote always includes the link.</summary>
    private async Task<string?> EnsureBookingUrlAsync(Guid leadId, CancellationToken cancellationToken)
    {
        var now = DateTimeOffset.UtcNow;
        var invitation = await _meetingsRepository.FindOpenInvitationAsync(leadId, "discovery", now, cancellationToken);
        if (invitation is null)
        {
            var type = await _meetingsRepository.FindMeetingTypeAsync("discovery", cancellationToken);
            if (type is null) return null;
            invitation = new MeetingInvitation
            {
                LeadId = leadId,
                MeetingTypeKey = type.Key,
                Token = GelyxLabs.Application.Features.Meetings.MeetingReminders.CreateAttendeeToken(),
                ExpiresAt = now.AddDays(14)
            };
            await _meetingsRepository.AddInvitationAsync(invitation, cancellationToken);
            await _meetingsRepository.SaveChangesAsync(cancellationToken);
        }
        var baseUrl = (_configuration["Web:PublicBaseUrl"] ?? "https://gelyxs-labs.vercel.app").TrimEnd('/');
        return $"{baseUrl}/agendar/{invitation.Token}";
    }
}

public sealed class GetLeadActivitiesHandler : IQueryHandler<GetLeadActivitiesQuery, IReadOnlyList<LeadActivityDto>>
{
    private readonly ILeadsRepository _repository;
    public GetLeadActivitiesHandler(ILeadsRepository repository) => _repository = repository;

    public async Task<Result<IReadOnlyList<LeadActivityDto>>> Handle(GetLeadActivitiesQuery query, CancellationToken cancellationToken)
    {
        var lead = await _repository.FindByIdAsync(query.LeadId, cancellationToken);
        if (lead is null) return Result.Failure<IReadOnlyList<LeadActivityDto>>(LeadsError.NotFound);
        var items = await _repository.GetActivitiesAsync(query.LeadId, cancellationToken);
        return Result.Success<IReadOnlyList<LeadActivityDto>>(items.Select(a => new LeadActivityDto(a.Id, a.Type, a.Description, a.CreatedAt)).ToArray());
    }
}

public sealed class ResendLeadQuoteHandler : ICommandHandler<ResendLeadQuoteCommand, LeadDto>
{
    private readonly ILeadsRepository _repository;
    private readonly IEmailSender _emailSender;
    private readonly IAuditLogger _auditLogger;
    private readonly GelyxLabs.Application.Abstractions.Messaging.IWhatsAppSender _whatsAppSender;

    public ResendLeadQuoteHandler(ILeadsRepository repository, IEmailSender emailSender, IAuditLogger auditLogger,
        GelyxLabs.Application.Abstractions.Messaging.IWhatsAppSender whatsAppSender)
    {
        _repository = repository;
        _emailSender = emailSender;
        _auditLogger = auditLogger;
        _whatsAppSender = whatsAppSender;
    }

    public async Task<Result<LeadDto>> Handle(ResendLeadQuoteCommand command, CancellationToken cancellationToken)
    {
        var lead = await _repository.FindByIdAsync(command.Id, cancellationToken);
        if (lead is null) return Result.Failure<LeadDto>(LeadsError.NotFound);
        if (lead.RespondedAt is null || string.IsNullOrWhiteSpace(lead.ResponseBody))
            return Result.Failure<LeadDto>(LeadsError.NotResponded);

        var subject = lead.ResponseSubject ?? $"Cotización GELYX Labs - {lead.ProjectType ?? lead.Service ?? "desarrollo"}";
        if (command.Channel == "email")
        {
            await _emailSender.SendAsync(new EmailMessage(lead.Email, subject,
                EmailLayout.Wrap(subject, QuoteTemplateBuilder.ToHtml(lead.ResponseBody)), "es"), cancellationToken);
        }
        else if (command.Channel == "whatsapp" && _whatsAppSender.IsConfigured && !string.IsNullOrWhiteSpace(lead.Phone))
        {
            await _whatsAppSender.SendTextAsync(lead.Phone, $"{subject}\n\n{lead.ResponseBody}", cancellationToken);
        }

        lead.ResponseChannel = command.Channel;
        await _repository.AddActivityAsync(new LeadActivity
        {
            LeadId = lead.Id,
            Type = "quote_resent",
            Description = $"Cotización reenviada por {command.Channel}"
        }, cancellationToken);
        await _repository.SaveChangesAsync(cancellationToken);
        await _auditLogger.LogAsync("lead.quote_resent", "lead", lead.Id.ToString(),
            new Dictionary<string, object?> { ["leadId"] = lead.Id, ["channel"] = command.Channel }, cancellationToken);

        var dto = await _repository.GetLeadAsync(lead.Id, cancellationToken)
            ?? throw new InvalidOperationException("The resent lead could not be loaded.");
        return Result.Success(dto);
    }
}

public sealed class ExportLeadsHandler : IQueryHandler<ExportLeadsQuery, string>
{
    private readonly ILeadsRepository _repository;
    public ExportLeadsHandler(ILeadsRepository repository) => _repository = repository;

    public async Task<Result<string>> Handle(ExportLeadsQuery query, CancellationToken cancellationToken)
    {
        var sb = new System.Text.StringBuilder();
        sb.Append(GelyxLabs.Application.Csv.Row("Nombre", "Correo", "Teléfono", "Empresa", "Proyecto", "Estado", "Reunión", "Fecha reunión", "Creado"));
        await foreach (var lead in _repository.ExportLeadsAsync(cancellationToken))
        {
            sb.Append(GelyxLabs.Application.Csv.Row(lead.Name, lead.Email, lead.Phone, lead.Company, lead.ProjectType ?? lead.Service,
                lead.Status, lead.MeetingStatus, lead.MeetingAt?.ToString("yyyy-MM-dd HH:mm"), lead.CreatedAt.ToString("yyyy-MM-dd HH:mm")));
        }
        return Result.Success(sb.ToString());
    }
}
