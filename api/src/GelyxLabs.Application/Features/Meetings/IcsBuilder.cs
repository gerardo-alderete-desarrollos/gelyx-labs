namespace GelyxLabs.Application.Features.Meetings;

using System.Text;

/// <summary>
/// Builds RFC 5545 calendar invites and Google Calendar "add event" links.
/// </summary>
public static class IcsBuilder
{
    public static string Build(
        Guid uid,
        string summary,
        string description,
        DateTimeOffset startsAt,
        DateTimeOffset endsAt,
        string organizerEmail,
        string attendeeEmail,
        string? location = null)
    {
        var sb = new StringBuilder();
        sb.Append("BEGIN:VCALENDAR\r\n");
        sb.Append("VERSION:2.0\r\n");
        sb.Append("PRODID:-//GELYX Labs//Meetings//ES\r\n");
        sb.Append("CALSCALE:GREGORIAN\r\n");
        sb.Append("METHOD:REQUEST\r\n");
        sb.Append("BEGIN:VEVENT\r\n");
        Append(sb, "UID", uid + "@gelyxlabs.com");
        Append(sb, "DTSTAMP", Utc(startsAt));
        Append(sb, "DTSTART", Utc(startsAt));
        Append(sb, "DTEND", Utc(endsAt));
        Append(sb, "SUMMARY", Escape(summary));
        Append(sb, "DESCRIPTION", Escape(description));
        if (!string.IsNullOrWhiteSpace(location)) Append(sb, "LOCATION", Escape(location));
        Append(sb, "ORGANIZER;CN=GELYX Labs", "mailto:" + organizerEmail);
        Append(sb, "ATTENDEE;CN=Cliente;RSVP=TRUE", "mailto:" + attendeeEmail);
        sb.Append("STATUS:CONFIRMED\r\n");
        sb.Append("SEQUENCE:0\r\n");
        sb.Append("END:VEVENT\r\n");
        sb.Append("END:VCALENDAR\r\n");
        return sb.ToString();
    }

    public static string GoogleCalendarLink(string summary, string description, DateTimeOffset startsAt, DateTimeOffset endsAt, string? location = null)
    {
        var dates = $"{Utc(startsAt)}/{Utc(endsAt)}";
        var query = new StringBuilder("https://calendar.google.com/calendar/render?action=TEMPLATE");
        query.Append("&text=").Append(Uri.EscapeDataString(summary));
        query.Append("&dates=").Append(Uri.EscapeDataString(dates));
        query.Append("&details=").Append(Uri.EscapeDataString(description));
        if (!string.IsNullOrWhiteSpace(location)) query.Append("&location=").Append(Uri.EscapeDataString(location));
        return query.ToString();
    }

    private static string Utc(DateTimeOffset value) => value.UtcDateTime.ToString("yyyyMMdd'T'HHmmss'Z'");

    private static string Escape(string value) =>
        value.Replace("\\", "\\\\").Replace(";", "\\;").Replace(",", "\\,").Replace("\r\n", "\\n").Replace("\n", "\\n");

    private static void Append(StringBuilder sb, string key, string value)
    {
        var line = key + ":" + value;
        // RFC 5545: fold long lines at 73 characters.
        while (line.Length > 73)
        {
            sb.Append(line[..73]).Append("\r\n ");
            line = line[73..];
        }
        sb.Append(line).Append("\r\n");
    }
}
