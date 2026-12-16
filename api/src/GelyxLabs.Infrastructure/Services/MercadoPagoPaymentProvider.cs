namespace GelyxLabs.Infrastructure.Services;

using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using GelyxLabs.Application.Abstractions.Payments;
using Microsoft.Extensions.Configuration;

public sealed class MercadoPagoPaymentProvider : IPaymentProvider
{
    private readonly HttpClient _http;
    private readonly IConfiguration _configuration;

    public MercadoPagoPaymentProvider(HttpClient http, IConfiguration configuration)
    {
        _http = http;
        _configuration = configuration;
    }

    private string AccessToken =>
        _configuration["MercadoPago:AccessToken"]
        ?? throw new InvalidOperationException("MercadoPago:AccessToken is not configured.");

    public async Task<PaymentPreferenceDto> CreatePreferenceAsync(PaymentPreferenceRequest request, CancellationToken cancellationToken)
    {
        var token = AccessToken;
        // Test checkouts must be paid by a Mercado Pago test user: pre-filling a real payer
        // email locks the field and the payment is rejected.
        var isTest = token.StartsWith("TEST-", StringComparison.Ordinal);
        using var message = new HttpRequestMessage(HttpMethod.Post, "checkout/preferences");
        message.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
        message.Content = JsonContent.Create(new
        {
            items = new[]
            {
                new { title = request.Concept, quantity = 1, unit_price = request.Amount, currency_id = "MXN" }
            },
            external_reference = request.MilestoneId.ToString(),
            notification_url = request.NotificationUrl,
            back_urls = new
            {
                success = request.SuccessUrl,
                pending = request.PendingUrl,
                failure = request.FailureUrl
            },
            auto_return = "approved",
            payer = isTest || string.IsNullOrWhiteSpace(request.PayerEmail) ? null : new { email = request.PayerEmail },
            metadata = new { milestone_id = request.MilestoneId }
        });

        using var response = await _http.SendAsync(message, cancellationToken);
        response.EnsureSuccessStatusCode();
        using var document = JsonDocument.Parse(await response.Content.ReadAsStringAsync(cancellationToken));
        var root = document.RootElement;
        var preferenceId = root.TryGetProperty("id", out var id) ? id.GetString() ?? "" : "";
        var initPoint = root.TryGetProperty("init_point", out var init) ? init.GetString() : null;
        var sandboxPoint = root.TryGetProperty("sandbox_init_point", out var sandbox) ? sandbox.GetString() : null;
        // Test credentials must use the sandbox checkout so test users can pay.
        var point = isTest ? sandboxPoint ?? initPoint : initPoint;
        return new PaymentPreferenceDto(preferenceId, point ?? throw new InvalidOperationException("Mercado Pago did not return an init point."));
    }

    public async Task<PaymentInfo?> GetPaymentAsync(string paymentId, CancellationToken cancellationToken)
    {
        using var message = new HttpRequestMessage(HttpMethod.Get, $"v1/payments/{Uri.EscapeDataString(paymentId)}");
        message.Headers.Authorization = new AuthenticationHeaderValue("Bearer", AccessToken);
        using var response = await _http.SendAsync(message, cancellationToken);
        if (!response.IsSuccessStatusCode) return null;

        using var document = JsonDocument.Parse(await response.Content.ReadAsStringAsync(cancellationToken));
        var root = document.RootElement;
        var id = root.TryGetProperty("id", out var idElement)
            ? idElement.ValueKind == JsonValueKind.Number ? idElement.GetRawText() : idElement.GetString()
            : paymentId;
        return new PaymentInfo(
            id ?? paymentId,
            root.TryGetProperty("status", out var status) ? status.GetString() ?? "" : "",
            root.TryGetProperty("external_reference", out var reference) ? reference.GetString() : null,
            root.TryGetProperty("transaction_amount", out var amount) && amount.TryGetDecimal(out var value) ? value : 0m);
    }
}
