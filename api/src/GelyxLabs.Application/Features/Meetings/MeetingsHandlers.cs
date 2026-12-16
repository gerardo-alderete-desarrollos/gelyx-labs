namespace GelyxLabs.Application.Features.Meetings;

using GelyxLabs.Application.Abstractions.Audit;
using GelyxLabs.Application.Abstractions.Calendar;
using GelyxLabs.Application.Abstractions.Cqrs;
using GelyxLabs.Application.Abstractions.Email;
using GelyxLabs.Application.Abstractions.Security;
using GelyxLabs.Application.Features.Leads;
using GelyxLabs.Application.Features.Notifications;
using GelyxLabs.Domain.Common;
using GelyxLabs.Domain.Entities;
using GelyxLabs.Domain.Errors;
using Microsoft.Extensions.Configuration;
using System.Security.Cryptography;
using System.Globalization;

internal sealed record InvitationContext(MeetingInvitation Invitation, Lead Lead, MeetingType Type, string BookingUrl);

internal static class MeetingInvitations
{
    public static async Task<Result<InvitationContext>> CreateAsync(
        IMeetingsRepository repository, Guid leadId, string meetingTypeKey, string baseUrl, DateTimeOffset now, CancellationToken cancellationToken)
    {
        var lead = await repository.FindLeadAsync(leadId, cancellationToken);
        if (lead is null) return Result.Failure<InvitationContext>(MeetingsError.LeadNotFound);
        var type = await repository.FindMeetingTypeAsync(meetingTypeKey, cancellationToken);
        if (type is null || !type.IsActive) return Result.Failure<InvitationContext>(MeetingsError.MeetingTypeNotFound);

        var meetings = await repository.GetMeetingsByLeadAsync(leadId, cancellationToken);
        var project = await repository.FindProjectByLeadAsync(leadId, cancellationToken);
        var supportPlan = project?.SupportPlanName ?? QuoteTemplateBuilder.ParseQuote(lead.QuoteJson)?.SupportPlanName;
        var eligibility = MeetingEligibility.Check(type, lead, meetings, project, supportPlan, now);
        if (!eligibility.IsEligible)
            return Result.Failure<InvitationContext>(new Error("meeting_type_not_allowed", eligibility.Reason ?? MeetingsError.MeetingTypeNotAllowed.Description));

        var invitation = new MeetingInvitation
        {
            LeadId = lead.Id,
            MeetingTypeKey = type.Key,
            Token = MeetingReminders.CreateAttendeeToken(),
            ExpiresAt = now.AddDays(14)
        };
        await repository.AddInvitationAsync(invitation, cancellationToken);
        await repository.SaveChangesAsync(cancellationToken);
        return Result.Success(new InvitationContext(invitation, lead, type, $"{baseUrl.TrimEnd('/')}/agendar/{invitation.Token}"));
    }

    public static string BaseUrl(IConfiguration configuration) =>
        (configuration["Web:PublicBaseUrl"] ?? "https://gelyxs-labs.vercel.app").TrimEnd('/');
}

public sealed class CreateMeetingInvitationHandler : ICommandHandler<CreateMeetingInvitationCommand, MeetingInvitationDto>
{
    private readonly IMeetingsRepository _repository;
    private readonly IAuditLogger _auditLogger;
    private readonly IConfiguration _configuration;

    public CreateMeetingInvitationHandler(IMeetingsRepository repository, IAuditLogger auditLogger, IConfiguration configuration)
    {
        _repository = repository;
        _auditLogger = auditLogger;
        _configuration = configuration;
    }

    public async Task<Result<MeetingInvitationDto>> Handle(CreateMeetingInvitationCommand command, CancellationToken cancellationToken)
    {
        var created = await MeetingInvitations.CreateAsync(_repository, command.LeadId, command.MeetingTypeKey,
            MeetingInvitations.BaseUrl(_configuration), DateTimeOffset.UtcNow, cancellationToken);
        if (created.IsFailure) return Result.Failure<MeetingInvitationDto>(created.Error);

        var context = created.Value!;
        await _auditLogger.LogAsync("meeting.invitation_created", "meeting_invitation", context.Invitation.Id.ToString(),
            new Dictionary<string, object?> { ["leadId"] = context.Lead.Id, ["meetingType"] = context.Type.Key }, cancellationToken);
        return Result.Success(new MeetingInvitationDto(context.Invitation.Id, context.Invitation.LeadId, context.Invitation.MeetingTypeKey,
            context.Invitation.Token, context.BookingUrl, context.Invitation.ExpiresAt, context.Invitation.IsUsed));
    }
}

public sealed class SendMeetingInvitationHandler : ICommandHandler<SendMeetingInvitationCommand, MeetingInvitationDto>
{
    private readonly IMeetingsRepository _repository;
    private readonly IEmailQueue _emailQueue;
    private readonly IAuditLogger _auditLogger;
    private readonly IConfiguration _configuration;

    public SendMeetingInvitationHandler(IMeetingsRepository repository, IEmailQueue emailQueue, IAuditLogger auditLogger, IConfiguration configuration)
    {
        _repository = repository;
        _emailQueue = emailQueue;
        _auditLogger = auditLogger;
        _configuration = configuration;
    }

    public async Task<Result<MeetingInvitationDto>> Handle(SendMeetingInvitationCommand command, CancellationToken cancellationToken)
    {
        var created = await MeetingInvitations.CreateAsync(_repository, command.LeadId, command.MeetingTypeKey,
            MeetingInvitations.BaseUrl(_configuration), DateTimeOffset.UtcNow, cancellationToken);
        if (created.IsFailure) return Result.Failure<MeetingInvitationDto>(created.Error);

        var context = created.Value!;
        var html = EmailLayout.Wrap(
            "Agenda tu reunión con GELYX Labs",
            $"""
            <p>Hola {System.Net.WebUtility.HtmlEncode(context.Lead.Name)},</p>
            <p>Te compartimos el enlace para agendar tu <strong>{System.Net.WebUtility.HtmlEncode(context.Type.Name)}</strong> ({context.Type.DurationMinutes} min).</p>
            <p>Horario de atención: lunes a sábado, 8:00 a 22:00 (hora de Ciudad de México).</p>
            """,
            "Agendar reunión", context.BookingUrl);
        await _emailQueue.EnqueueAsync(new EmailMessage(context.Lead.Email, $"Agenda tu {context.Type.Name} - GELYX Labs", html, "es"), cancellationToken);
        await _auditLogger.LogAsync("meeting.invitation_sent", "meeting_invitation", context.Invitation.Id.ToString(),
            new Dictionary<string, object?> { ["leadId"] = context.Lead.Id, ["meetingType"] = context.Type.Key, ["channel"] = "email" }, cancellationToken);

        return Result.Success(new MeetingInvitationDto(context.Invitation.Id, context.Invitation.LeadId, context.Invitation.MeetingTypeKey,
            context.Invitation.Token, context.BookingUrl, context.Invitation.ExpiresAt, context.Invitation.IsUsed));
    }
}

public sealed class GetMeetingEligibilityHandler : IQueryHandler<GetMeetingEligibilityQuery, IReadOnlyList<MeetingEligibilityDto>>
{
    private readonly IMeetingsRepository _repository;

    public GetMeetingEligibilityHandler(IMeetingsRepository repository) => _repository = repository;

    public async Task<Result<IReadOnlyList<MeetingEligibilityDto>>> Handle(GetMeetingEligibilityQuery query, CancellationToken cancellationToken)
    {
        var lead = await _repository.FindLeadAsync(query.LeadId, cancellationToken);
        if (lead is null) return Result.Failure<IReadOnlyList<MeetingEligibilityDto>>(MeetingsError.LeadNotFound);
        var meetings = await _repository.GetMeetingsByLeadAsync(lead.Id, cancellationToken);
        var project = await _repository.FindProjectByLeadAsync(lead.Id, cancellationToken);
        var supportPlan = project?.SupportPlanName ?? QuoteTemplateBuilder.ParseQuote(lead.QuoteJson)?.SupportPlanName;
        var types = await _repository.GetMeetingTypesAsync(cancellationToken);
        var now = DateTimeOffset.UtcNow;
        return Result.Success<IReadOnlyList<MeetingEligibilityDto>>(types
            .Select(type =>
            {
                var eligibility = MeetingEligibility.Check(type, lead, meetings, project, supportPlan, now);
                return new MeetingEligibilityDto(type.Key, type.Name, type.DurationMinutes, eligibility.IsEligible, eligibility.Reason);
            })
            .ToArray());
    }
}

public static class SupportPlanRules
{
    /// <summary>Negocio or Premium plans include the monthly report meeting.</summary>
    public static bool HasReportPlan(string? quoteJson)
    {
        var quote = QuoteTemplateBuilder.ParseQuote(quoteJson);
        var name = quote?.SupportPlanName?.Trim().ToLowerInvariant();
        return name is "negocio" or "premium";
    }
}

public sealed class GetPublicInvitationHandler : IQueryHandler<GetPublicInvitationQuery, PublicInvitationDto>
{
    private readonly IMeetingsRepository _repository;

    public GetPublicInvitationHandler(IMeetingsRepository repository) => _repository = repository;

    public async Task<Result<PublicInvitationDto>> Handle(GetPublicInvitationQuery query, CancellationToken cancellationToken)
    {
        var invitation = await _repository.FindInvitationByTokenAsync(query.Token, cancellationToken);
        if (invitation is null) return Result.Failure<PublicInvitationDto>(MeetingsError.InvitationNotFound);
        var now = DateTimeOffset.UtcNow;
        if (invitation.ExpiresAt is not null && invitation.ExpiresAt < now && !invitation.IsUsed)
            return Result.Failure<PublicInvitationDto>(MeetingsError.InvitationExpired);

        var lead = await _repository.FindLeadAsync(invitation.LeadId, cancellationToken);
        var type = await _repository.FindMeetingTypeAsync(invitation.MeetingTypeKey, cancellationToken)
            ?? throw new InvalidOperationException("The meeting type of the invitation no longer exists.");

        IReadOnlyList<DaySlotsDto> days = [];
        if (!invitation.IsUsed)
        {
            var advisors = await _repository.GetAdvisorsAsync(true, cancellationToken);
            var holidays = await _repository.GetHolidaysAsync(null, cancellationToken);
            var meetings = await _repository.GetMeetingsInRangeAsync(now, now.AddDays(31), cancellationToken);
            days = MeetingAvailability.Compute(now, 30, type.DurationMinutes, advisors.Count,
                holidays.Select(h => h.Date).ToHashSet(), meetings);
        }

        return Result.Success(new PublicInvitationDto(
            lead?.Name ?? "Cliente",
            lead?.Email,
            lead?.Phone,
            type.Key,
            type.Name,
            type.DurationMinutes,
            type.ExtensionMinutes,
            invitation.IsUsed,
            invitation.ExpiresAt,
            days));
    }
}

public sealed class BookMeetingHandler : ICommandHandler<BookMeetingCommand, BookedMeetingDto>
{
    private readonly IMeetingsRepository _repository;
    private readonly IEmailQueue _emailQueue;
    private readonly IGoogleCalendar _googleCalendar;
    private readonly IConfiguration _configuration;
    private readonly INotificationService _notificationService;

    public BookMeetingHandler(IMeetingsRepository repository, IEmailQueue emailQueue, IGoogleCalendar googleCalendar, IConfiguration configuration, INotificationService notificationService)
    {
        _repository = repository;
        _emailQueue = emailQueue;
        _googleCalendar = googleCalendar;
        _configuration = configuration;
        _notificationService = notificationService;
    }

    public async Task<Result<BookedMeetingDto>> Handle(BookMeetingCommand command, CancellationToken cancellationToken)
    {
        var invitation = await _repository.FindInvitationByTokenAsync(command.Token, cancellationToken);
        if (invitation is null) return Result.Failure<BookedMeetingDto>(MeetingsError.InvitationNotFound);
        if (invitation.IsUsed) return Result.Failure<BookedMeetingDto>(MeetingsError.InvitationUsed);
        var now = DateTimeOffset.UtcNow;
        if (invitation.ExpiresAt is not null && invitation.ExpiresAt < now)
            return Result.Failure<BookedMeetingDto>(MeetingsError.InvitationExpired);

        var type = await _repository.FindMeetingTypeAsync(invitation.MeetingTypeKey, cancellationToken)
            ?? throw new InvalidOperationException("The meeting type of the invitation no longer exists.");

        // Serialize the availability check and the insert (advisory lock inside a transaction).
        var meeting = await _repository.ExecuteWithBookingLockAsync<Domain.Entities.Meeting?>(async () =>
        {
            var advisors = await _repository.GetAdvisorsAsync(true, cancellationToken);
            var holidays = await _repository.GetHolidaysAsync(null, cancellationToken);
            var meetings = await _repository.GetMeetingsInRangeAsync(now, now.AddDays(31), cancellationToken);

            var duration = type.DurationMinutes + (command.Extend ? type.ExtensionMinutes : 0);
            var days = MeetingAvailability.Compute(now, 30, duration, advisors.Count,
                holidays.Select(h => h.Date).ToHashSet(), meetings);
            if (!MeetingAvailability.IsOffered(days, command.StartsAt)) return null;

            var endsAt = command.StartsAt.AddMinutes(duration);
            var advisor = advisors
                .OrderBy(a => meetings.Count(m => m.Status == "confirmed" && m.StartsAt < endsAt && m.StartsAt.AddMinutes(m.DurationMinutes) > command.StartsAt))
                .ThenBy(a => a.SortOrder)
                .FirstOrDefault();

            var created = new Domain.Entities.Meeting
            {
                LeadId = invitation.LeadId,
                MeetingTypeKey = type.Key,
                AdvisorId = advisor?.Id,
                StartsAt = command.StartsAt,
                DurationMinutes = duration,
                Status = "confirmed",
                AttendeeName = command.Name.Trim(),
                AttendeeEmail = command.Email.Trim(),
                AttendeePhone = command.Phone?.Trim(),
                AttendeeToken = MeetingReminders.CreateAttendeeToken(),
                PrivacyAcceptedAt = command.PrivacyAccepted ? DateTimeOffset.UtcNow : null
            };
            await _repository.AddMeetingAsync(created, cancellationToken);
            invitation.IsUsed = true;
            await _repository.AddRemindersAsync(MeetingReminders.Create(created.Id, created.StartsAt, now), cancellationToken);
            await _repository.SaveChangesAsync(cancellationToken);

            var lead = await _repository.FindLeadAsync(invitation.LeadId, cancellationToken);
            if (lead is not null)
            {
                lead.MeetingStatus = "scheduled";
                lead.MeetingAt = created.StartsAt;
                await _repository.AddLeadActivityAsync(new LeadActivity
                {
                    LeadId = lead.Id,
                    Type = "meeting_scheduled",
                    Description = $"Reunión agendada: {type.Name} el {MeetingTexts.Local(created.StartsAt)}"
                }, cancellationToken);
                await _repository.SaveChangesAsync(cancellationToken);
            }
            return created;
        }, cancellationToken);
        if (meeting is null) return Result.Failure<BookedMeetingDto>(MeetingsError.SlotUnavailable);

        await _notificationService.NotifyAsync(new NotificationRequest(
            "meeting.booked",
            new Dictionary<string, object?>
            {
                ["name"] = meeting.AttendeeName,
                ["startsAt"] = meeting.StartsAt.ToString("O", System.Globalization.CultureInfo.InvariantCulture)
            },
            "/dashboard/meetings",
            "meetings.read"), cancellationToken);

        var advisor = meeting.AdvisorId is null ? null : await _repository.FindAdvisorAsync(meeting.AdvisorId.Value, cancellationToken);
        var endsAt = meeting.StartsAt.AddMinutes(meeting.DurationMinutes);

        // Sync with Google Calendar (never blocks the booking if it fails).
        CalendarEventResult? calendarResult = null;
        try
        {
            calendarResult = await _googleCalendar.CreateEventAsync(new CalendarEvent(
                advisor?.CalendarId ?? "primary",
                Summary(type.Name),
                Description(type.Name, meeting.DurationMinutes),
                meeting.StartsAt,
                endsAt,
                meeting.AttendeeEmail), cancellationToken);
            if (calendarResult?.EventId is not null)
            {
                meeting.GoogleEventId = calendarResult.EventId;
                await _repository.SaveChangesAsync(cancellationToken);
            }
        }
        catch
        {
            // Calendar sync is best-effort; the meeting stays booked.
        }

        await EnqueueEmailsAsync(meeting, type.Name, advisor?.Email, calendarResult?.MeetingLink, cancellationToken);

        return Result.Success(new BookedMeetingDto(meeting.Id, meeting.StartsAt, meeting.DurationMinutes, type.Name, meeting.Status));
    }

    private static string Summary(string typeName) => $"Reunión GELYX Labs: {typeName}";

    private static string Description(string typeName, int durationMinutes) =>
        $"Reunión de {typeName} con GELYX Labs. Duración: {durationMinutes} minutos.";

    private async Task EnqueueEmailsAsync(Domain.Entities.Meeting meeting, string typeName, string? advisorEmail, string? meetingLink, CancellationToken cancellationToken)
    {
        var local = TimeZoneInfo.ConvertTime(meeting.StartsAt, MeetingAvailability.TimeZone);
        var localEnd = local.AddMinutes(meeting.DurationMinutes);
        var culture = CultureInfo.GetCultureInfo("es-MX");
        var when = $"{local.ToString("dddd d 'de' MMMM 'de' yyyy", culture)}, de {local:HH:mm} a {localEnd:HH:mm} (hora de Ciudad de México)";
        var summary = Summary(typeName);
        var description = Description(typeName, meeting.DurationMinutes);
        var organizer = _configuration["Leads:NotifyEmail"] ?? "gelyxlabs@gmail.com";

        var ics = IcsBuilder.Build(meeting.Id, summary, description, meeting.StartsAt, localEnd, organizer, meeting.AttendeeEmail);
        var googleLink = IcsBuilder.GoogleCalendarLink(summary, description, meeting.StartsAt, localEnd);
        var manageUrl = MeetingReminders.ManageUrl(_configuration["Web:PublicBaseUrl"] ?? "https://gelyxs-labs.vercel.app", meeting.AttendeeToken ?? "");
        var attendeeHtml = EmailLayout.Wrap(
            "Tu reunión está confirmada",
            $"""
            <p><strong>{System.Net.WebUtility.HtmlEncode(typeName)}</strong></p>
            <p>{when}</p>
            {(string.IsNullOrWhiteSpace(meetingLink) ? "" : $"<p>Videollamada: <a href=\"{meetingLink}\">{meetingLink}</a></p>")}
            <p>El archivo adjunto (.ics) funciona con Outlook y Apple Calendar.</p>
            <p><a href="{manageUrl}">Cancelar o reprogramar</a> (hasta 1 hora antes).</p>
            """,
            "Agregar a Google Calendar", googleLink);
        await _emailQueue.EnqueueAsync(new EmailMessage(meeting.AttendeeEmail, summary, attendeeHtml, "es",
            [new EmailAttachment("reunion-gelyx-labs.ics", "text/calendar; method=REQUEST", System.Text.Encoding.UTF8.GetBytes(ics))]), cancellationToken);

        var notifyTo = _configuration["Leads:NotifyEmail"];
        if (!string.IsNullOrWhiteSpace(notifyTo))
        {
            var internalHtml = EmailLayout.Wrap(
                "Nueva reunión agendada",
                $"""
                <p><strong>Tipo:</strong> {System.Net.WebUtility.HtmlEncode(typeName)}</p>
                <p><strong>Fecha:</strong> {when}</p>
                <p><strong>Cliente:</strong> {System.Net.WebUtility.HtmlEncode(meeting.AttendeeName)} · {System.Net.WebUtility.HtmlEncode(meeting.AttendeeEmail)} · {System.Net.WebUtility.HtmlEncode(meeting.AttendeePhone ?? "-")}</p>
                <p><strong>Asesor:</strong> {System.Net.WebUtility.HtmlEncode(advisorEmail ?? "Por asignar")}</p>
                """);
            await _emailQueue.EnqueueAsync(new EmailMessage(notifyTo, $"Reunión agendada: {typeName} - {meeting.AttendeeName}", internalHtml, "es",
                [new EmailAttachment("reunion-gelyx-labs.ics", "text/calendar; method=REQUEST", System.Text.Encoding.UTF8.GetBytes(ics))]), cancellationToken);
        }
    }
}

internal static class MeetingTexts
{
    public static string Local(DateTimeOffset value) =>
        TimeZoneInfo.ConvertTime(value, MeetingAvailability.TimeZone)
            .ToString("dd/MM/yyyy HH:mm", CultureInfo.GetCultureInfo("es-MX")) + " (CDMX)";
}

public sealed class GetMeetingsHandler : IQueryHandler<GetMeetingsQuery, IReadOnlyList<MeetingDto>>
{
    private readonly IMeetingsRepository _repository;
    private readonly ICurrentUserService _currentUser;
    private readonly IPermissionService _permissionService;

    public GetMeetingsHandler(IMeetingsRepository repository, ICurrentUserService currentUser, IPermissionService permissionService)
    {
        _repository = repository;
        _currentUser = currentUser;
        _permissionService = permissionService;
    }

    public async Task<Result<IReadOnlyList<MeetingDto>>> Handle(GetMeetingsQuery query, CancellationToken cancellationToken)
    {
        var scope = await MeetingAccess.ResolveAsync(_repository, _currentUser, _permissionService, cancellationToken);
        var items = await _repository.GetMeetingsAsync(scope.AdvisorId, cancellationToken);
        return Result.Success<IReadOnlyList<MeetingDto>>(items.Select(m => new MeetingDto(
            m.Id, m.LeadId, m.MeetingTypeKey, m.AdvisorId, m.StartsAt, m.DurationMinutes,
            m.Status, m.AttendeeName, m.AttendeeEmail, m.AttendeePhone, m.CreatedAt)).ToArray());
    }
}

internal static class MeetingEmails
{
    public static async Task SendCancellationAsync(IEmailQueue emailQueue, IConfiguration configuration, Domain.Entities.Meeting meeting, CancellationToken cancellationToken)
    {
        var manageUrl = MeetingReminders.ManageUrl(configuration["Web:PublicBaseUrl"] ?? "https://gelyxs-labs.vercel.app", meeting.AttendeeToken ?? "");
        var html = EmailLayout.Wrap(
            "Tu reunión fue cancelada",
            $"""
            <p>La reunión del {MeetingTexts.Local(meeting.StartsAt)} fue cancelada.</p>
            <p>Puedes revisar el estado o agendar de nuevo desde el enlace.</p>
            """,
            "Ver mi reunión", manageUrl);
        await emailQueue.EnqueueAsync(new EmailMessage(meeting.AttendeeEmail, "Reunión cancelada - GELYX Labs", html, "es"), cancellationToken);
        var notifyTo = configuration["Leads:NotifyEmail"];
        if (!string.IsNullOrWhiteSpace(notifyTo))
        {
            var internalHtml = EmailLayout.Wrap(
                "Reunión cancelada",
                $"""
                <p>Cliente: {System.Net.WebUtility.HtmlEncode(meeting.AttendeeName)} · {System.Net.WebUtility.HtmlEncode(meeting.AttendeeEmail)}</p>
                <p>Fecha original: {MeetingTexts.Local(meeting.StartsAt)}</p>
                """);
            await emailQueue.EnqueueAsync(new EmailMessage(notifyTo, $"Reunión cancelada: {meeting.AttendeeName}", internalHtml, "es"), cancellationToken);
        }
    }
}

public sealed class CancelMeetingHandler : ICommandHandler<CancelMeetingCommand, MeetingDto>
{
    private readonly IMeetingsRepository _repository;
    private readonly IAuditLogger _auditLogger;
    private readonly IGoogleCalendar _googleCalendar;
    private readonly IEmailQueue _emailQueue;
    private readonly IConfiguration _configuration;
    private readonly ICurrentUserService _currentUser;
    private readonly IPermissionService _permissionService;

    public CancelMeetingHandler(IMeetingsRepository repository, IAuditLogger auditLogger, IGoogleCalendar googleCalendar, IEmailQueue emailQueue, IConfiguration configuration, ICurrentUserService currentUser, IPermissionService permissionService)
    {
        _repository = repository;
        _auditLogger = auditLogger;
        _googleCalendar = googleCalendar;
        _emailQueue = emailQueue;
        _configuration = configuration;
        _currentUser = currentUser;
        _permissionService = permissionService;
    }

    public async Task<Result<MeetingDto>> Handle(CancelMeetingCommand command, CancellationToken cancellationToken)
    {
        var meeting = await _repository.FindMeetingAsync(command.Id, cancellationToken);
        if (meeting is null) return Result.Failure<MeetingDto>(MeetingsError.MeetingNotFound);
        if (!await MeetingAccess.CanAccessMeetingAsync(_repository, meeting.AdvisorId, _currentUser, _permissionService, cancellationToken))
            return Result.Failure<MeetingDto>(MeetingsError.MeetingNotFound);
        meeting.Status = "cancelled";
        var reminders = await _repository.GetRemindersAsync(meeting.Id, cancellationToken);
        foreach (var reminder in reminders.Where(r => r.Status == "pending")) reminder.Status = "cancelled";
        if (meeting.LeadId is not null)
        {
            var lead = await _repository.FindLeadAsync(meeting.LeadId.Value, cancellationToken);
            if (lead is not null)
            {
                lead.MeetingStatus = "cancelled";
                await _repository.AddLeadActivityAsync(new LeadActivity
                {
                    LeadId = lead.Id,
                    Type = "meeting_cancelled",
                    Description = $"Reunión cancelada por el equipo (era el {MeetingTexts.Local(meeting.StartsAt)})"
                }, cancellationToken);
            }
        }
        await _repository.SaveChangesAsync(cancellationToken);
        await MeetingEmails.SendCancellationAsync(_emailQueue, _configuration, meeting, cancellationToken);
        if (!string.IsNullOrWhiteSpace(meeting.GoogleEventId))
        {
            try
            {
                var advisor = meeting.AdvisorId is null ? null : await _repository.FindAdvisorAsync(meeting.AdvisorId.Value, cancellationToken);
                await _googleCalendar.CancelEventAsync(advisor?.CalendarId ?? "primary", meeting.GoogleEventId, cancellationToken);
            }
            catch
            {
                // Calendar sync is best-effort; the meeting stays cancelled locally.
            }
        }
        await _auditLogger.LogAsync("meeting.cancelled", "meeting", meeting.Id.ToString(), new Dictionary<string, object?> { ["meetingId"] = meeting.Id }, cancellationToken);
        return Result.Success(new MeetingDto(meeting.Id, meeting.LeadId, meeting.MeetingTypeKey, meeting.AdvisorId,
            meeting.StartsAt, meeting.DurationMinutes, meeting.Status, meeting.AttendeeName, meeting.AttendeeEmail, meeting.AttendeePhone, meeting.CreatedAt));
    }
}

public sealed class GetHolidaysHandler : IQueryHandler<GetHolidaysQuery, IReadOnlyList<HolidayDto>>
{
    private readonly IMeetingsRepository _repository;
    public GetHolidaysHandler(IMeetingsRepository repository) => _repository = repository;

    public async Task<Result<IReadOnlyList<HolidayDto>>> Handle(GetHolidaysQuery query, CancellationToken cancellationToken)
    {
        var items = await _repository.GetHolidaysAsync(query.Year, cancellationToken);
        return Result.Success<IReadOnlyList<HolidayDto>>(items.Select(h => new HolidayDto(h.Id, h.Date, h.Name, h.IsBridge)).ToArray());
    }
}

public sealed class CreateHolidayHandler : ICommandHandler<CreateHolidayCommand, HolidayDto>
{
    private readonly IMeetingsRepository _repository;
    public CreateHolidayHandler(IMeetingsRepository repository) => _repository = repository;

    public async Task<Result<HolidayDto>> Handle(CreateHolidayCommand command, CancellationToken cancellationToken)
    {
        var existing = await _repository.GetHolidaysAsync(command.Date.Year, cancellationToken);
        if (existing.Any(h => h.Date == command.Date)) return Result.Failure<HolidayDto>(MeetingsError.HolidayDuplicate);
        var holiday = new Domain.Entities.Holiday { Date = command.Date, Name = command.Name.Trim(), IsBridge = command.IsBridge };
        await _repository.AddHolidayAsync(holiday, cancellationToken);
        await _repository.SaveChangesAsync(cancellationToken);
        return Result.Success(new HolidayDto(holiday.Id, holiday.Date, holiday.Name, holiday.IsBridge));
    }
}

public sealed class DeleteHolidayHandler : ICommandHandler<DeleteHolidayCommand>
{
    private readonly IMeetingsRepository _repository;
    public DeleteHolidayHandler(IMeetingsRepository repository) => _repository = repository;

    public async Task<Result> Handle(DeleteHolidayCommand command, CancellationToken cancellationToken)
    {
        var holiday = await _repository.FindHolidayAsync(command.Id, cancellationToken);
        if (holiday is null) return Result.Failure(MeetingsError.HolidayNotFound);
        await _repository.DeleteHolidayAsync(holiday, cancellationToken);
        await _repository.SaveChangesAsync(cancellationToken);
        return Result.Success();
    }
}

public sealed class GetAdvisorsHandler : IQueryHandler<GetAdvisorsQuery, IReadOnlyList<AdvisorDto>>
{
    private readonly IMeetingsRepository _repository;
    public GetAdvisorsHandler(IMeetingsRepository repository) => _repository = repository;

    public async Task<Result<IReadOnlyList<AdvisorDto>>> Handle(GetAdvisorsQuery query, CancellationToken cancellationToken)
    {
        return Result.Success(await _repository.GetAdvisorDtosAsync(cancellationToken));
    }
}

public sealed class CreateAdvisorHandler : ICommandHandler<CreateAdvisorCommand, AdvisorDto>
{
    private readonly IMeetingsRepository _repository;
    public CreateAdvisorHandler(IMeetingsRepository repository) => _repository = repository;

    public async Task<Result<AdvisorDto>> Handle(CreateAdvisorCommand command, CancellationToken cancellationToken)
    {
        Guid? userId = null;
        string? userEmail = null;
        if (!string.IsNullOrWhiteSpace(command.UserEmail))
        {
            var user = await _repository.FindUserByEmailAsync(command.UserEmail.Trim(), cancellationToken);
            if (user is null) return Result.Failure<AdvisorDto>(MeetingsError.AdvisorUserNotFound);
            if (await _repository.FindAdvisorByUserIdAsync(user.Id, cancellationToken) is not null)
                return Result.Failure<AdvisorDto>(MeetingsError.AdvisorUserAlreadyLinked);
            userId = user.Id;
            userEmail = user.Email;
        }

        var advisor = new Domain.Entities.Advisor { Name = command.Name.Trim(), Email = command.Email.Trim(), CalendarId = command.CalendarId?.Trim(), UserId = userId, IsActive = true };
        await _repository.AddAdvisorAsync(advisor, cancellationToken);
        await _repository.SaveChangesAsync(cancellationToken);
        return Result.Success(new AdvisorDto(advisor.Id, advisor.Name, advisor.Email, advisor.CalendarId, advisor.IsActive, advisor.UserId, userEmail));
    }
}

public sealed class DeleteAdvisorHandler : ICommandHandler<DeleteAdvisorCommand>
{
    private readonly IMeetingsRepository _repository;
    public DeleteAdvisorHandler(IMeetingsRepository repository) => _repository = repository;

    public async Task<Result> Handle(DeleteAdvisorCommand command, CancellationToken cancellationToken)
    {
        var advisor = await _repository.FindAdvisorAsync(command.Id, cancellationToken);
        if (advisor is null) return Result.Failure(MeetingsError.AdvisorNotFound);
        await _repository.DeleteAdvisorAsync(advisor, cancellationToken);
        await _repository.SaveChangesAsync(cancellationToken);
        return Result.Success();
    }
}

public sealed class GetMeetingTypesHandler : IQueryHandler<GetMeetingTypesQuery, IReadOnlyList<MeetingTypeDto>>
{
    private readonly IMeetingsRepository _repository;
    public GetMeetingTypesHandler(IMeetingsRepository repository) => _repository = repository;

    public async Task<Result<IReadOnlyList<MeetingTypeDto>>> Handle(GetMeetingTypesQuery query, CancellationToken cancellationToken)
    {
        var items = await _repository.GetMeetingTypesAsync(cancellationToken);
        return Result.Success<IReadOnlyList<MeetingTypeDto>>(items.Select(t => new MeetingTypeDto(t.Key, t.Name, t.DurationMinutes, t.ExtensionMinutes, t.RequiresSupportPlan)).ToArray());
    }
}

public sealed class GetPublicMeetingHandler : IQueryHandler<GetPublicMeetingQuery, PublicMeetingDto>
{
    private readonly IMeetingsRepository _repository;

    public GetPublicMeetingHandler(IMeetingsRepository repository) => _repository = repository;

    public async Task<Result<PublicMeetingDto>> Handle(GetPublicMeetingQuery query, CancellationToken cancellationToken)
    {
        var meeting = await _repository.FindMeetingByAttendeeTokenAsync(query.Token, cancellationToken);
        if (meeting is null) return Result.Failure<PublicMeetingDto>(MeetingsError.MeetingNotFound);
        var type = await _repository.FindMeetingTypeAsync(meeting.MeetingTypeKey, cancellationToken);

        var now = DateTimeOffset.UtcNow;
        var deadline = meeting.StartsAt.AddHours(-1);
        var canChange = meeting.Status == "confirmed" && now < deadline;
        IReadOnlyList<DaySlotsDto> days = [];
        if (canChange)
        {
            var advisors = await _repository.GetAdvisorsAsync(true, cancellationToken);
            var holidays = await _repository.GetHolidaysAsync(null, cancellationToken);
            var meetings = (await _repository.GetMeetingsInRangeAsync(now, now.AddDays(31), cancellationToken))
                .Where(m => m.Id != meeting.Id).ToArray();
            days = MeetingAvailability.Compute(now, 30, meeting.DurationMinutes, advisors.Count,
                holidays.Select(h => h.Date).ToHashSet(), meetings);
        }

        return Result.Success(new PublicMeetingDto(type?.Name ?? meeting.MeetingTypeKey, meeting.StartsAt,
            meeting.DurationMinutes, meeting.Status, canChange, deadline, null, days));
    }
}

public sealed class CancelPublicMeetingHandler : ICommandHandler<CancelPublicMeetingCommand, PublicMeetingDto>
{
    private readonly IMeetingsRepository _repository;
    private readonly IGoogleCalendar _googleCalendar;
    private readonly IEmailQueue _emailQueue;
    private readonly IConfiguration _configuration;
    private readonly INotificationService _notificationService;

    public CancelPublicMeetingHandler(IMeetingsRepository repository, IGoogleCalendar googleCalendar, IEmailQueue emailQueue, IConfiguration configuration, INotificationService notificationService)
    {
        _repository = repository;
        _googleCalendar = googleCalendar;
        _emailQueue = emailQueue;
        _configuration = configuration;
        _notificationService = notificationService;
    }

    public async Task<Result<PublicMeetingDto>> Handle(CancelPublicMeetingCommand command, CancellationToken cancellationToken)
    {
        var meeting = await _repository.FindMeetingByAttendeeTokenAsync(command.Token, cancellationToken);
        if (meeting is null) return Result.Failure<PublicMeetingDto>(MeetingsError.MeetingNotFound);
        if (meeting.Status != "confirmed") return Result.Failure<PublicMeetingDto>(MeetingsError.MeetingCancelled);
        if (DateTimeOffset.UtcNow >= meeting.StartsAt.AddHours(-1)) return Result.Failure<PublicMeetingDto>(MeetingsError.ChangeTooLate);

        meeting.Status = "cancelled";
        var reminders = await _repository.GetRemindersAsync(meeting.Id, cancellationToken);
        foreach (var reminder in reminders.Where(r => r.Status == "pending")) reminder.Status = "cancelled";
        if (meeting.LeadId is not null)
        {
            var lead = await _repository.FindLeadAsync(meeting.LeadId.Value, cancellationToken);
            if (lead is not null)
            {
                lead.MeetingStatus = "cancelled";
                await _repository.AddLeadActivityAsync(new LeadActivity
                {
                    LeadId = lead.Id,
                    Type = "meeting_cancelled",
                    Description = $"Reunión cancelada por el cliente (era el {MeetingTexts.Local(meeting.StartsAt)})"
                }, cancellationToken);
            }
        }
        await _repository.SaveChangesAsync(cancellationToken);
        await _notificationService.NotifyAsync(new NotificationRequest(
            "meeting.cancelled",
            new Dictionary<string, object?> { ["name"] = meeting.AttendeeName, ["startsAt"] = meeting.StartsAt.ToString("O", System.Globalization.CultureInfo.InvariantCulture) },
            "/dashboard/meetings",
            "meetings.read"), cancellationToken);
        await MeetingEmails.SendCancellationAsync(_emailQueue, _configuration, meeting, cancellationToken);
        await CancelGoogleEventAsync(meeting, cancellationToken);
        var type = await _repository.FindMeetingTypeAsync(meeting.MeetingTypeKey, cancellationToken);
        return Result.Success(new PublicMeetingDto(type?.Name ?? meeting.MeetingTypeKey, meeting.StartsAt,
            meeting.DurationMinutes, meeting.Status, false, meeting.StartsAt.AddHours(-1), null, []));
    }

    private async Task CancelGoogleEventAsync(Domain.Entities.Meeting meeting, CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(meeting.GoogleEventId)) return;
        try
        {
            var advisor = meeting.AdvisorId is null ? null : await _repository.FindAdvisorAsync(meeting.AdvisorId.Value, cancellationToken);
            await _googleCalendar.CancelEventAsync(advisor?.CalendarId ?? "primary", meeting.GoogleEventId, cancellationToken);
        }
        catch
        {
            // Best-effort calendar sync.
        }
    }
}

public sealed class ReschedulePublicMeetingHandler : ICommandHandler<ReschedulePublicMeetingCommand, PublicMeetingDto>
{
    private readonly IMeetingsRepository _repository;
    private readonly IGoogleCalendar _googleCalendar;
    private readonly IEmailQueue _emailQueue;
    private readonly IConfiguration _configuration;
    private readonly INotificationService _notificationService;

    public ReschedulePublicMeetingHandler(IMeetingsRepository repository, IGoogleCalendar googleCalendar, IEmailQueue emailQueue, IConfiguration configuration, INotificationService notificationService)
    {
        _repository = repository;
        _googleCalendar = googleCalendar;
        _emailQueue = emailQueue;
        _configuration = configuration;
        _notificationService = notificationService;
    }

    public async Task<Result<PublicMeetingDto>> Handle(ReschedulePublicMeetingCommand command, CancellationToken cancellationToken)
    {
        var meeting = await _repository.FindMeetingByAttendeeTokenAsync(command.Token, cancellationToken);
        if (meeting is null) return Result.Failure<PublicMeetingDto>(MeetingsError.MeetingNotFound);
        if (meeting.Status != "confirmed") return Result.Failure<PublicMeetingDto>(MeetingsError.MeetingCancelled);
        if (DateTimeOffset.UtcNow >= meeting.StartsAt.AddHours(-1)) return Result.Failure<PublicMeetingDto>(MeetingsError.ChangeTooLate);

        var result = await MeetingRescheduler.ApplyAsync(_repository, _googleCalendar, _emailQueue, _configuration, meeting, command.StartsAt, cancellationToken);
        if (result.IsFailure) return Result.Failure<PublicMeetingDto>(result.Error);

        await _notificationService.NotifyAsync(new NotificationRequest(
            "meeting.rescheduled",
            new Dictionary<string, object?> { ["name"] = meeting.AttendeeName, ["startsAt"] = meeting.StartsAt.ToString("O", System.Globalization.CultureInfo.InvariantCulture) },
            "/dashboard/meetings",
            "meetings.read"), cancellationToken);

        var typeName = result.Value!.Type?.Name ?? meeting.MeetingTypeKey;
        return Result.Success(new PublicMeetingDto(typeName, meeting.StartsAt, meeting.DurationMinutes, meeting.Status,
            true, meeting.StartsAt.AddHours(-1), null, result.Value.Days));
    }
}

public sealed class RescheduleMeetingHandler : ICommandHandler<RescheduleMeetingCommand, MeetingDto>
{
    private readonly IMeetingsRepository _repository;
    private readonly IGoogleCalendar _googleCalendar;
    private readonly IEmailQueue _emailQueue;
    private readonly IConfiguration _configuration;
    private readonly ICurrentUserService _currentUser;
    private readonly IPermissionService _permissionService;

    public RescheduleMeetingHandler(IMeetingsRepository repository, IGoogleCalendar googleCalendar, IEmailQueue emailQueue, IConfiguration configuration, ICurrentUserService currentUser, IPermissionService permissionService)
    {
        _repository = repository;
        _googleCalendar = googleCalendar;
        _emailQueue = emailQueue;
        _configuration = configuration;
        _currentUser = currentUser;
        _permissionService = permissionService;
    }

    public async Task<Result<MeetingDto>> Handle(RescheduleMeetingCommand command, CancellationToken cancellationToken)
    {
        var meeting = await _repository.FindMeetingAsync(command.Id, cancellationToken);
        if (meeting is null) return Result.Failure<MeetingDto>(MeetingsError.MeetingNotFound);
        if (!await MeetingAccess.CanAccessMeetingAsync(_repository, meeting.AdvisorId, _currentUser, _permissionService, cancellationToken))
            return Result.Failure<MeetingDto>(MeetingsError.MeetingNotFound);
        if (meeting.Status != "confirmed") return Result.Failure<MeetingDto>(MeetingsError.MeetingCancelled);

        var result = await MeetingRescheduler.ApplyAsync(_repository, _googleCalendar, _emailQueue, _configuration, meeting, command.StartsAt, cancellationToken);
        if (result.IsFailure) return Result.Failure<MeetingDto>(result.Error);

        return Result.Success(new MeetingDto(meeting.Id, meeting.LeadId, meeting.MeetingTypeKey, meeting.AdvisorId,
            meeting.StartsAt, meeting.DurationMinutes, meeting.Status, meeting.AttendeeName, meeting.AttendeeEmail, meeting.AttendeePhone, meeting.CreatedAt));
    }
}

public sealed class GetMeetingAvailabilityHandler : IQueryHandler<GetMeetingAvailabilityQuery, IReadOnlyList<DaySlotsDto>>
{
    private readonly IMeetingsRepository _repository;
    private readonly ICurrentUserService _currentUser;
    private readonly IPermissionService _permissionService;

    public GetMeetingAvailabilityHandler(IMeetingsRepository repository, ICurrentUserService currentUser, IPermissionService permissionService)
    {
        _repository = repository;
        _currentUser = currentUser;
        _permissionService = permissionService;
    }

    public async Task<Result<IReadOnlyList<DaySlotsDto>>> Handle(GetMeetingAvailabilityQuery query, CancellationToken cancellationToken)
    {
        var meeting = await _repository.FindMeetingAsync(query.Id, cancellationToken);
        if (meeting is null) return Result.Failure<IReadOnlyList<DaySlotsDto>>(MeetingsError.MeetingNotFound);
        if (!await MeetingAccess.CanAccessMeetingAsync(_repository, meeting.AdvisorId, _currentUser, _permissionService, cancellationToken))
            return Result.Failure<IReadOnlyList<DaySlotsDto>>(MeetingsError.MeetingNotFound);
        var now = DateTimeOffset.UtcNow;
        var advisors = await _repository.GetAdvisorsAsync(true, cancellationToken);
        var holidays = await _repository.GetHolidaysAsync(null, cancellationToken);
        var meetings = (await _repository.GetMeetingsInRangeAsync(now, now.AddDays(31), cancellationToken))
            .Where(m => m.Id != meeting.Id).ToArray();
        return Result.Success(MeetingAvailability.Compute(now, 30, meeting.DurationMinutes, advisors.Count,
            holidays.Select(h => h.Date).ToHashSet(), meetings));
    }
}

public sealed class ExportMeetingsHandler : IQueryHandler<ExportMeetingsQuery, string>
{
    private readonly IMeetingsRepository _repository;
    private readonly ICurrentUserService _currentUser;
    private readonly IPermissionService _permissionService;

    public ExportMeetingsHandler(IMeetingsRepository repository, ICurrentUserService currentUser, IPermissionService permissionService)
    {
        _repository = repository;
        _currentUser = currentUser;
        _permissionService = permissionService;
    }

    public async Task<Result<string>> Handle(ExportMeetingsQuery query, CancellationToken cancellationToken)
    {
        var scope = await MeetingAccess.ResolveAsync(_repository, _currentUser, _permissionService, cancellationToken);
        var sb = new System.Text.StringBuilder();
        sb.Append(GelyxLabs.Application.Csv.Row("Fecha", "Tipo", "Estado", "Cliente", "Correo", "Teléfono", "Duración (min)", "Google Event"));
        await foreach (var meeting in _repository.ExportMeetingsAsync(scope.AdvisorId, cancellationToken))
        {
            sb.Append(GelyxLabs.Application.Csv.Row(meeting.StartsAt.ToString("yyyy-MM-dd HH:mm"), meeting.MeetingTypeKey,
                meeting.Status, meeting.AttendeeName, meeting.AttendeeEmail, meeting.AttendeePhone,
                meeting.DurationMinutes.ToString(), meeting.GoogleEventId));
        }
        return Result.Success(sb.ToString());
    }
}
