namespace GelyxLabs.Application.Features.Meetings;

using GelyxLabs.Domain.Entities;

/// <summary>
/// Reminder schedule for confirmed meetings: 24 h, 1 h, 30 min and 15 min before.
/// Only future reminders are created.
/// </summary>
public static class MeetingReminders
{
    public static readonly (string Kind, TimeSpan Offset)[] Schedule =
    [
        ("24h", TimeSpan.FromHours(24)),
        ("1h", TimeSpan.FromHours(1)),
        ("30m", TimeSpan.FromMinutes(30)),
        ("15m", TimeSpan.FromMinutes(15))
    ];

    public static IReadOnlyList<MeetingReminder> Create(Guid meetingId, DateTimeOffset startsAt, DateTimeOffset now) =>
        Schedule
            .Where(r => startsAt - r.Offset > now)
            .Select(r => new MeetingReminder
            {
                MeetingId = meetingId,
                Kind = r.Kind,
                SendAt = startsAt - r.Offset
            })
            .ToArray();

    public static string ManageUrl(string publicBaseUrl, string attendeeToken) =>
        $"{publicBaseUrl.TrimEnd('/')}/reunion/{attendeeToken}";

    /// <summary>Daily maintenance: expired invitations and old closed meetings are removed.</summary>
    public static bool IsMaintenanceDue(DateTimeOffset? lastRun, DateTimeOffset now, TimeSpan interval) =>
        lastRun is null || now - lastRun.Value >= interval;

    /// <summary>A confirmed meeting whose end time already passed is marked as done.</summary>
    public static bool ShouldMarkDone(Meeting meeting, DateTimeOffset now) =>
        meeting.Status == "confirmed" && meeting.StartsAt.AddMinutes(meeting.DurationMinutes) < now;

    public static string CreateAttendeeToken() =>
        Convert.ToBase64String(System.Security.Cryptography.RandomNumberGenerator.GetBytes(24)).Replace('+', '-').Replace('/', '_').TrimEnd('=');
}
