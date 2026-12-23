namespace GelyxLabs.Application.Features.Leads;

using GelyxLabs.Application.Abstractions.Messaging;
using GelyxLabs.Application.Features.Meetings;
using GelyxLabs.Domain.Entities;
using Microsoft.Extensions.Configuration;

/// <summary>
/// Ensures a lead always has an open discovery booking invitation and returns its public URL.
/// Shared by the response template and the booking-link delivery handlers.
/// </summary>
internal static class LeadBookingLinks
{
    public static async Task<string?> EnsureAsync(
        ILeadsRepository leads,
        IMeetingsRepository meetings,
        Guid leadId,
        IConfiguration configuration,
        CancellationToken cancellationToken)
    {
        var now = DateTimeOffset.UtcNow;
        var invitation = await meetings.FindOpenInvitationAsync(leadId, MeetingEligibility.Discovery, now, cancellationToken);
        if (invitation is null)
        {
            var type = await meetings.FindMeetingTypeAsync(MeetingEligibility.Discovery, cancellationToken);
            if (type is null || !type.IsActive) return null;
            invitation = new MeetingInvitation
            {
                LeadId = leadId,
                MeetingTypeKey = type.Key,
                Token = MeetingReminders.CreateAttendeeToken(),
                ExpiresAt = now.AddDays(14)
            };
            await meetings.AddInvitationAsync(invitation, cancellationToken);
            await meetings.SaveChangesAsync(cancellationToken);
        }
        var baseUrl = (configuration["Web:PublicBaseUrl"] ?? "https://gelyxs-labs.vercel.app").TrimEnd('/');
        return $"{baseUrl}/agendar/{invitation.Token}";
    }

    /// <summary>Builds the wa.me fallback URL used when the Cloud API cannot deliver directly.</summary>
    public static string? WaMeFallback(string? phone, string subject, string body)
    {
        var digits = WhatsAppPhone.Normalize(phone);
        if (digits is null) return null;
        var text = Uri.EscapeDataString($"{subject}\n\n{body}");
        return $"https://wa.me/{digits}?text={text}";
    }
}
