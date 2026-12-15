namespace GelyxLabs.Api.Services.Calendar;

using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Serialization;
using GelyxLabs.Application.Abstractions.Calendar;
using GelyxLabs.Api.Services.Email;
using Microsoft.Extensions.Options;

/// <summary>
/// Google Calendar integration using the same OAuth client as the Gmail sender.
/// Requires the refresh token to include the calendar.events scope.
/// </summary>
public sealed class GoogleCalendarService : IGoogleCalendar
{
    private readonly HttpClient _http;
    private readonly EmailOptions _options;

    public GoogleCalendarService(HttpClient http, IOptions<EmailOptions> options)
    {
        _http = http;
        _options = options.Value;
    }

    private bool IsConfigured =>
        !string.IsNullOrWhiteSpace(_options.GmailClientId) &&
        !string.IsNullOrWhiteSpace(_options.GmailClientSecret) &&
        !string.IsNullOrWhiteSpace(_options.GmailRefreshToken);

    public async Task<CalendarEventResult?> CreateEventAsync(CalendarEvent calendarEvent, CancellationToken cancellationToken = default)
    {
        if (!IsConfigured) return null;
        var token = await GetAccessTokenAsync(cancellationToken);
        var calendarId = Uri.EscapeDataString(string.IsNullOrWhiteSpace(calendarEvent.CalendarId) ? "primary" : calendarEvent.CalendarId);

        var payload = new
        {
            summary = calendarEvent.Summary,
            description = calendarEvent.Description,
            location = calendarEvent.Location,
            start = new { dateTime = calendarEvent.StartsAt.ToString("o"), timeZone = "America/Mexico_City" },
            end = new { dateTime = calendarEvent.EndsAt.ToString("o"), timeZone = "America/Mexico_City" },
            attendees = string.IsNullOrWhiteSpace(calendarEvent.AttendeeEmail) ? null : new[] { new { email = calendarEvent.AttendeeEmail } },
            conferenceData = new
            {
                createRequest = new
                {
                    requestId = Guid.NewGuid().ToString("N"),
                    conferenceSolutionKey = new { type = "hangoutsMeet" }
                }
            }
        };

        using var req = new HttpRequestMessage(HttpMethod.Post,
            $"https://www.googleapis.com/calendar/v3/calendars/{calendarId}/events?conferenceDataVersion=1&sendUpdates=none")
        {
            Content = JsonContent.Create(payload)
        };
        req.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
        using var resp = await _http.SendAsync(req, cancellationToken);
        if (!resp.IsSuccessStatusCode)
        {
            throw new InvalidOperationException($"Google Calendar event creation failed ({(int)resp.StatusCode}): {await resp.Content.ReadAsStringAsync(cancellationToken)}");
        }
        var eventResponse = await resp.Content.ReadFromJsonAsync<EventResponse>(cancellationToken);
        return new CalendarEventResult(eventResponse?.Id, eventResponse?.HangoutLink);
    }

    public async Task CancelEventAsync(string calendarId, string eventId, CancellationToken cancellationToken = default)
    {
        if (!IsConfigured) return;
        var token = await GetAccessTokenAsync(cancellationToken);
        var calendar = Uri.EscapeDataString(string.IsNullOrWhiteSpace(calendarId) ? "primary" : calendarId);
        using var req = new HttpRequestMessage(HttpMethod.Delete,
            $"https://www.googleapis.com/calendar/v3/calendars/{calendar}/events/{Uri.EscapeDataString(eventId)}?sendUpdates=none");
        req.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
        using var resp = await _http.SendAsync(req, cancellationToken);
        // 404/410: already gone, treat as cancelled.
        if (!resp.IsSuccessStatusCode && resp.StatusCode is not (System.Net.HttpStatusCode.NotFound or System.Net.HttpStatusCode.Gone))
        {
            throw new InvalidOperationException($"Google Calendar event cancellation failed ({(int)resp.StatusCode}).");
        }
    }

    public async Task<CalendarEventChanges?> GetEventChangesAsync(string calendarId, string? syncToken, CancellationToken cancellationToken = default)
    {
        if (!IsConfigured) return null;
        var token = await GetAccessTokenAsync(cancellationToken);
        var calendar = Uri.EscapeDataString(string.IsNullOrWhiteSpace(calendarId) ? "primary" : calendarId);

        var events = new List<CalendarEventChange>();
        string? pageToken = null;
        string? nextSyncToken = null;
        do
        {
            var parameters = new List<string> { "singleEvents=true", "showDeleted=true", "maxResults=2500" };
            if (string.IsNullOrWhiteSpace(syncToken))
            {
                var now = DateTimeOffset.UtcNow;
                parameters.Add($"timeMin={Uri.EscapeDataString(now.AddDays(-7).ToString("o"))}");
                parameters.Add($"timeMax={Uri.EscapeDataString(now.AddDays(120).ToString("o"))}");
            }
            else
            {
                parameters.Add($"syncToken={Uri.EscapeDataString(syncToken)}");
            }
            if (pageToken is not null) parameters.Add($"pageToken={Uri.EscapeDataString(pageToken)}");

            using var req = new HttpRequestMessage(HttpMethod.Get,
                $"https://www.googleapis.com/calendar/v3/calendars/{calendar}/events?{string.Join("&", parameters)}");
            req.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
            using var resp = await _http.SendAsync(req, cancellationToken);
            if (resp.StatusCode == System.Net.HttpStatusCode.Gone)
            {
                return new CalendarEventChanges([], null, SyncTokenInvalid: true);
            }
            if (!resp.IsSuccessStatusCode)
            {
                throw new InvalidOperationException($"Google Calendar event listing failed ({(int)resp.StatusCode}).");
            }

            using var document = JsonDocument.Parse(await resp.Content.ReadAsStringAsync(cancellationToken));
            if (document.RootElement.TryGetProperty("items", out var items) && items.ValueKind == JsonValueKind.Array)
            {
                foreach (var item in items.EnumerateArray())
                {
                    var id = item.TryGetProperty("id", out var idElement) ? idElement.GetString() : null;
                    if (string.IsNullOrWhiteSpace(id)) continue;
                    events.Add(new CalendarEventChange(
                        id,
                        item.TryGetProperty("status", out var statusElement) ? statusElement.GetString() ?? "confirmed" : "confirmed",
                        ReadDate(item, "start"),
                        ReadDate(item, "end"),
                        item.TryGetProperty("summary", out var summaryElement) ? summaryElement.GetString() : null));
                }
            }

            pageToken = document.RootElement.TryGetProperty("nextPageToken", out var nextPageElement) ? nextPageElement.GetString() : null;
            nextSyncToken = document.RootElement.TryGetProperty("nextSyncToken", out var nextSyncElement) ? nextSyncElement.GetString() : null;
        } while (pageToken is not null);

        return new CalendarEventChanges(events, nextSyncToken);
    }

    private static DateTimeOffset? ReadDate(JsonElement item, string property)
    {
        if (!item.TryGetProperty(property, out var element) || !element.TryGetProperty("dateTime", out var dateTime)) return null;
        return DateTimeOffset.TryParse(dateTime.GetString(), System.Globalization.CultureInfo.InvariantCulture,
            System.Globalization.DateTimeStyles.RoundtripKind, out var parsed)
            ? parsed
            : null;
    }

    private async Task<string> GetAccessTokenAsync(CancellationToken cancellationToken)
    {
        using var tokenRequest = new HttpRequestMessage(HttpMethod.Post, "https://oauth2.googleapis.com/token")
        {
            Content = new FormUrlEncodedContent(new Dictionary<string, string>
            {
                ["client_id"] = _options.GmailClientId!,
                ["client_secret"] = _options.GmailClientSecret!,
                ["refresh_token"] = _options.GmailRefreshToken!,
                ["grant_type"] = "refresh_token"
            })
        };
        using var resp = await _http.SendAsync(tokenRequest, cancellationToken);
        if (!resp.IsSuccessStatusCode)
        {
            throw new InvalidOperationException($"Google OAuth token failed ({(int)resp.StatusCode}).");
        }
        var token = (await resp.Content.ReadFromJsonAsync<TokenResponse>(cancellationToken: cancellationToken))?.AccessToken;
        if (string.IsNullOrWhiteSpace(token)) throw new InvalidOperationException("Google OAuth token response missing access_token.");
        return token;
    }

    private sealed record TokenResponse([property: JsonPropertyName("access_token")] string? AccessToken);

    private sealed record EventResponse(
        [property: JsonPropertyName("id")] string? Id,
        [property: JsonPropertyName("hangoutLink")] string? HangoutLink);
}
