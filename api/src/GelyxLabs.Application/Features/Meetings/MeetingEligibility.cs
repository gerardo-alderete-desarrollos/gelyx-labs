namespace GelyxLabs.Application.Features.Meetings;

using GelyxLabs.Domain.Entities;

public sealed record MeetingEligibilityResult(bool IsEligible, string? Reason)
{
    public static MeetingEligibilityResult Allowed() => new(true, null);
    public static MeetingEligibilityResult Blocked(string reason) => new(false, reason);
}

/// <summary>
/// Decides which meeting types can be scheduled for a lead based on its state:
/// existing meetings of the same type, the client project stage and the support plan.
/// </summary>
public static class MeetingEligibility
{
    public const string Discovery = "discovery";
    public const string FirstReview = "first_review";
    public const string Delivery = "delivery";
    public const string SupportReport = "support_report";

    public static MeetingEligibilityResult Check(
        MeetingType type,
        Lead lead,
        IReadOnlyList<Meeting> meetings,
        ClientProject? project,
        string? supportPlanName,
        DateTimeOffset now)
    {
        var sameType = meetings
            .Where(m => m.MeetingTypeKey == type.Key && m.Status == "confirmed")
            .ToList();

        switch (type.Key)
        {
            case Discovery:
                return sameType.Count > 0
                    ? MeetingEligibilityResult.Blocked("Ya existe una videollamada inicial agendada o realizada para este lead.")
                    : MeetingEligibilityResult.Allowed();

            case FirstReview:
                if (project is null) return MeetingEligibilityResult.Blocked("El lead necesita un proyecto de cliente (créalo en Proyectos de clientes).");
                return sameType.Count > 0
                    ? MeetingEligibilityResult.Blocked("Ya existe una reunión de primera revisión para este proyecto.")
                    : MeetingEligibilityResult.Allowed();

            case Delivery:
                if (project is null) return MeetingEligibilityResult.Blocked("El lead necesita un proyecto de cliente.");
                if (project.Status is "quoted" or "accepted" or "intake")
                    return MeetingEligibilityResult.Blocked("El proyecto debe estar en desarrollo (o más avanzado) para agendar la entrega.");
                return sameType.Count > 0
                    ? MeetingEligibilityResult.Blocked("Ya existe una reunión de entrega para este proyecto.")
                    : MeetingEligibilityResult.Allowed();

            case SupportReport:
                if (!HasReportPlan(supportPlanName))
                    return MeetingEligibilityResult.Blocked("Se requiere un plan de soporte Negocio o Premium.");
                if (project is null) return MeetingEligibilityResult.Blocked("El lead necesita un proyecto de cliente.");
                var monthStart = FirstDayOfMonth(now);
                if (sameType.Any(m => m.StartsAt >= monthStart))
                    return MeetingEligibilityResult.Blocked("Ya hay un reporte de soporte agendado este mes.");
                return MeetingEligibilityResult.Allowed();

            default:
                return MeetingEligibilityResult.Allowed();
        }
    }

    public static bool HasReportPlan(string? supportPlanName)
    {
        var name = supportPlanName?.Trim().ToLowerInvariant();
        return name is "negocio" or "premium";
    }

    /// <summary>Start of the current month in the business time zone, as UTC.</summary>
    public static DateTimeOffset FirstDayOfMonth(DateTimeOffset now)
    {
        var local = TimeZoneInfo.ConvertTime(now, MeetingAvailability.TimeZone);
        var firstLocal = new DateTime(local.Year, local.Month, 1, 0, 0, 0, DateTimeKind.Unspecified);
        return new DateTimeOffset(firstLocal, MeetingAvailability.TimeZone.GetUtcOffset(firstLocal)).ToUniversalTime();
    }
}
