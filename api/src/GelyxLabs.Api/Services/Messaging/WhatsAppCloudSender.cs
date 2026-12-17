namespace GelyxLabs.Api.Services.Messaging;

using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using GelyxLabs.Application.Abstractions.Messaging;
using Microsoft.Extensions.Options;

public sealed class WhatsAppOptions
{
    public const string SectionName = "WhatsApp";

    public string? PhoneNumberId { get; set; }

    public string? AccessToken { get; set; }

    /// <summary>Meta app secret used to validate X-Hub-Signature-256 on webhooks.</summary>
    public string? AppSecret { get; set; }

    /// <summary>Token echoed during the webhook verification handshake.</summary>
    public string? VerifyToken { get; set; }

    public string ApiVersion { get; set; } = "v20.0";
}

/// <summary>WhatsApp Cloud API sender (Meta). Disabled unless credentials are configured.</summary>
public sealed class WhatsAppCloudSender : IWhatsAppSender
{
    private readonly HttpClient _http;
    private readonly WhatsAppOptions _options;

    public WhatsAppCloudSender(HttpClient http, IOptions<WhatsAppOptions> options)
    {
        _http = http;
        _options = options.Value;
    }

    public bool IsConfigured =>
        !string.IsNullOrWhiteSpace(_options.PhoneNumberId) && !string.IsNullOrWhiteSpace(_options.AccessToken);

    public async Task<string?> SendTextAsync(string toPhone, string text, CancellationToken cancellationToken = default)
    {
        if (!IsConfigured) throw new InvalidOperationException("WhatsApp Cloud API is not configured.");
        var to = WhatsAppPhone.Normalize(toPhone) ?? throw new ArgumentException("Invalid phone number.", nameof(toPhone));

        using var request = new HttpRequestMessage(HttpMethod.Post,
            $"https://graph.facebook.com/{_options.ApiVersion}/{_options.PhoneNumberId}/messages")
        {
            Content = JsonContent.Create(new
            {
                messaging_product = "whatsapp",
                to,
                type = "text",
                text = new { body = text }
            })
        };
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", _options.AccessToken);
        using var response = await _http.SendAsync(request, cancellationToken);
        if (!response.IsSuccessStatusCode)
        {
            var error = await response.Content.ReadAsStringAsync(cancellationToken);
            throw new InvalidOperationException($"WhatsApp Cloud API failed ({(int)response.StatusCode}): {error}");
        }
        using var body = JsonDocument.Parse(await response.Content.ReadAsStringAsync(cancellationToken));
        return body.RootElement.TryGetProperty("messages", out var messages) && messages.ValueKind == JsonValueKind.Array && messages.GetArrayLength() > 0 &&
               messages[0].TryGetProperty("id", out var id)
            ? id.GetString()
            : null;
    }
}
