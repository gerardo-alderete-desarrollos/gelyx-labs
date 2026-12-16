namespace GelyxLabs.Application.Features.ClientProjects;

using System.Security.Cryptography;
using System.Text;
using GelyxLabs.Application.Abstractions.Audit;
using GelyxLabs.Application.Abstractions.Cqrs;
using GelyxLabs.Application.Abstractions.Payments;
using GelyxLabs.Application.Features.Notifications;
using GelyxLabs.Domain.Common;
using GelyxLabs.Domain.Entities;

/// <summary>
/// Validates Mercado Pago webhook signatures: v1 = HMAC-SHA256(secret, "id:{data.id};request-id:{x-request-id};ts:{ts};").
/// </summary>
public static class MercadoPagoSignature
{
    public static bool IsValid(string? secret, string? dataId, string? requestId, string? signatureHeader)
    {
        if (string.IsNullOrWhiteSpace(secret) || string.IsNullOrWhiteSpace(dataId) || string.IsNullOrWhiteSpace(signatureHeader))
            return false;

        var parts = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        foreach (var part in signatureHeader.Split(',', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries))
        {
            var pair = part.Split('=', 2);
            if (pair.Length == 2) parts[pair[0]] = pair[1];
        }
        if (!parts.TryGetValue("ts", out var ts) || !parts.TryGetValue("v1", out var v1)) return false;

        var manifest = $"id:{dataId};request-id:{requestId};ts:{ts};";
        var expected = Convert.ToHexString(HMACSHA256.HashData(
            Encoding.UTF8.GetBytes(secret),
            Encoding.UTF8.GetBytes(manifest))).ToLowerInvariant();
        return CryptographicOperations.FixedTimeEquals(
            Encoding.UTF8.GetBytes(expected),
            Encoding.UTF8.GetBytes(v1.ToLowerInvariant()));
    }
}

public sealed record ProcessMercadoPagoPaymentCommand(string PaymentId) : ICommand<bool>;

public sealed class ProcessMercadoPagoPaymentHandler(
    IPaymentProvider provider,
    IFinalQuotesRepository repository,
    IProjectStatusAutomation automation,
    INotificationService notifications,
    IAuditLogger auditLogger) : ICommandHandler<ProcessMercadoPagoPaymentCommand, bool>
{
    public async Task<Result<bool>> Handle(ProcessMercadoPagoPaymentCommand command, CancellationToken cancellationToken)
    {
        var payment = await provider.GetPaymentAsync(command.PaymentId, cancellationToken);
        if (payment is null || payment.Status != "approved" ||
            !Guid.TryParse(payment.ExternalReference, out var milestoneId))
            return Result.Success(false);

        var milestone = await repository.FindMilestoneAsync(milestoneId, cancellationToken);
        if (milestone is null || milestone.Status == "paid") return Result.Success(false);

        var receipts = await repository.GetReceiptsAsync(milestone.ClientProjectId, cancellationToken);
        if (receipts.Any(receipt => receipt.Reference == payment.Id)) return Result.Success(false);

        var now = DateTimeOffset.UtcNow;
        milestone.Status = "paid";
        milestone.PaidAt = now;
        await repository.AddReceiptAsync(new PaymentReceipt
        {
            ClientProjectId = milestone.ClientProjectId,
            FinalQuoteId = milestone.FinalQuoteId,
            MilestoneId = milestone.Id,
            Amount = payment.Amount,
            Reference = payment.Id,
            Status = "verified",
            ReceivedAt = now,
            VerifiedAt = now
        }, cancellationToken);
        await repository.SaveChangesAsync(cancellationToken);

        await notifications.NotifyAsync(new NotificationRequest(
            "payment.approved",
            new Dictionary<string, object?> { ["concept"] = milestone.Concept, ["amount"] = payment.Amount.ToString("N2") },
            "/dashboard/client-projects",
            "client-projects.read"), cancellationToken);
        await auditLogger.LogAsync("payment.approved", "payment_milestone", milestone.Id.ToString(),
            new Dictionary<string, object?> { ["milestoneId"] = milestone.Id, ["paymentId"] = payment.Id, ["amount"] = payment.Amount }, cancellationToken);
        await automation.AdvanceAsync(milestone.ClientProjectId, "mercado_pago_approved", cancellationToken);

        return Result.Success(true);
    }
}
