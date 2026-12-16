namespace GelyxLabs.Application.Abstractions.Payments;

public sealed record PaymentPreferenceRequest(
    Guid MilestoneId,
    string Concept,
    decimal Amount,
    string? PayerEmail,
    string NotificationUrl,
    string SuccessUrl,
    string PendingUrl,
    string FailureUrl);

public sealed record PaymentPreferenceDto(string PreferenceId, string InitPoint);

public sealed record PaymentInfo(string Id, string Status, string? ExternalReference, decimal Amount);

public interface IPaymentProvider
{
    Task<PaymentPreferenceDto> CreatePreferenceAsync(PaymentPreferenceRequest request, CancellationToken cancellationToken);

    Task<PaymentInfo?> GetPaymentAsync(string paymentId, CancellationToken cancellationToken);
}
