namespace GelyxLabs.Api.Services.Email;

using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;
using GelyxLabs.Application.Abstractions.Email;
using Microsoft.Extensions.Options;

public sealed class GmailApiEmailSender : IEmailSender
{
    private readonly HttpClient _http;
    private readonly EmailOptions _options;

    public GmailApiEmailSender(HttpClient http, IOptions<EmailOptions> options)
    {
        _http = http;
        _options = options.Value;
    }

    public async Task SendAsync(EmailMessage message, CancellationToken cancellationToken = default)
    {
        var token = await GetAccessTokenAsync(cancellationToken);
        var mime = BuildMime(_options.GmailAccount!, message.To, message.Subject, message.HtmlBody, message.Attachments);
        var raw = Base64UrlEncode(Encoding.UTF8.GetBytes(mime));

        using var req = new HttpRequestMessage(HttpMethod.Post, "https://gmail.googleapis.com/gmail/v1/users/me/messages/send")
        {
            Content = JsonContent.Create(new { raw })
        };
        req.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);

        using var resp = await _http.SendAsync(req, cancellationToken);
        if (!resp.IsSuccessStatusCode)
        {
            var err = await SafeError(resp, cancellationToken);
            throw new InvalidOperationException($"Gmail API send failed ({(int)resp.StatusCode}): {err}");
        }
    }

    private async Task<string> GetAccessTokenAsync(CancellationToken ct)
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
        using var resp = await _http.SendAsync(tokenRequest, ct);
        if (!resp.IsSuccessStatusCode)
        {
            var err = await SafeError(resp, ct);
            throw new InvalidOperationException($"Gmail OAuth token failed ({(int)resp.StatusCode}): {err}");
        }
        var token = (await resp.Content.ReadFromJsonAsync<TokenResponse>(cancellationToken: ct))?.AccessToken;
        if (string.IsNullOrWhiteSpace(token)) throw new InvalidOperationException("Gmail OAuth token response missing access_token.");
        return token;
    }

    private static string BuildMime(string from, string to, string subject, string htmlBody, IReadOnlyList<EmailAttachment>? attachments = null)
    {
        var hasAttachments = attachments is { Count: > 0 };
        var mixedBoundary = "==mixed_" + Guid.NewGuid().ToString("N");
        var altBoundary = "==alt_" + Guid.NewGuid().ToString("N");
        var sb = new StringBuilder();
        sb.Append("From: ").Append(from).Append("\r\n");
        sb.Append("To: ").Append(to).Append("\r\n");
        sb.Append("Subject: ").Append(EncodeHeader(subject)).Append("\r\n");
        sb.Append("Reply-To: ").Append(from).Append("\r\n");
        sb.Append("MIME-Version: 1.0\r\n");
        if (hasAttachments)
        {
            sb.Append("Content-Type: multipart/mixed; boundary=\"").Append(mixedBoundary).Append("\"\r\n\r\n");
            sb.Append("--").Append(mixedBoundary).Append("\r\n");
        }
        sb.Append("Content-Type: multipart/alternative; boundary=\"").Append(altBoundary).Append("\"\r\n\r\n");
        // plain text fallback
        var plain = System.Text.RegularExpressions.Regex.Replace(htmlBody, "<[^>]+>", " ");
        plain = System.Net.WebUtility.HtmlDecode(plain);
        sb.Append("--").Append(altBoundary).Append("\r\n");
        sb.Append("Content-Type: text/plain; charset=\"UTF-8\"\r\n");
        sb.Append("Content-Transfer-Encoding: base64\r\n\r\n");
        sb.Append(Convert.ToBase64String(Encoding.UTF8.GetBytes(plain))).Append("\r\n");
        // html
        sb.Append("--").Append(altBoundary).Append("\r\n");
        sb.Append("Content-Type: text/html; charset=\"UTF-8\"\r\n");
        sb.Append("Content-Transfer-Encoding: base64\r\n\r\n");
        sb.Append(Convert.ToBase64String(Encoding.UTF8.GetBytes(htmlBody))).Append("\r\n");
        sb.Append("--").Append(altBoundary).Append("--\r\n");
        if (hasAttachments)
        {
            foreach (var attachment in attachments!)
            {
                sb.Append("--").Append(mixedBoundary).Append("\r\n");
                sb.Append("Content-Type: ").Append(attachment.ContentType).Append("; name=\"").Append(attachment.FileName).Append("\"\r\n");
                sb.Append("Content-Disposition: attachment; filename=\"").Append(attachment.FileName).Append("\"\r\n");
                sb.Append("Content-Transfer-Encoding: base64\r\n\r\n");
                sb.Append(Convert.ToBase64String(attachment.Content)).Append("\r\n");
            }
            sb.Append("--").Append(mixedBoundary).Append("--\r\n");
        }
        return sb.ToString();
    }

    private static string EncodeHeader(string value)
    {
        // RFC 2047 encoded-word for non-ascii/long subjects
        if (value.All(c => c <= 127)) return value;
        return "=?UTF-8?B?" + Convert.ToBase64String(Encoding.UTF8.GetBytes(value)) + "?=";
    }

    private static string Base64UrlEncode(byte[] bytes) =>
        Convert.ToBase64String(bytes).Replace('+', '-').Replace('/', '_').TrimEnd('=');

    private static async Task<string> SafeError(HttpResponseMessage response, CancellationToken ct)
    {
        try
        {
            using var doc = JsonDocument.Parse(await response.Content.ReadAsStringAsync(ct));
            if (doc.RootElement.TryGetProperty("error", out var err))
            {
                if (err.ValueKind == JsonValueKind.String) return err.GetString() ?? "unknown";
                if (err.TryGetProperty("message", out var msg)) return msg.GetString() ?? "unknown";
            }
        }
        catch { }
        return "unknown";
    }

    private sealed record TokenResponse([property: JsonPropertyName("access_token")] string? AccessToken);
}
