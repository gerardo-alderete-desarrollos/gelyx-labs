namespace GelyxLabs.Application.Features.ClientProjects;

using GelyxLabs.Application.Abstractions.Cqrs;
using GelyxLabs.Application.Abstractions.Email;
using GelyxLabs.Domain.Common;
using GelyxLabs.Domain.Entities;
using GelyxLabs.Domain.Errors;

public sealed record UploadIntakeFileCommand(string Token, Guid ItemId, string FileName, string ContentType, byte[] Content) : ICommand<IntakeItemDto>;
public sealed record UploadReceiptFileCommand(string Token, decimal Amount, string? Reference, string FileName, string ContentType, byte[] Content, Guid? MilestoneId = null) : ICommand<ReceiptDto>;
public sealed record GetPublicFileQuery(Guid Id, string Token) : IQuery<FileContentDto>;

public sealed record FileContentDto(byte[] Content, string FileName, string ContentType);

public interface IFileStorage
{
    Task<StoredFile> SaveAsync(byte[] content, string fileName, string contentType, string scope, string? accessToken, CancellationToken cancellationToken);
    Task<StoredFile?> FindAsync(Guid id, CancellationToken cancellationToken);
    Task SaveChangesAsync(CancellationToken cancellationToken);
}

public static class FileUploadRules
{
    public const int MaxSizeBytes = 5 * 1024 * 1024;
    private static readonly HashSet<string> Allowed = new(StringComparer.OrdinalIgnoreCase)
    {
        "application/pdf", "image/png", "image/jpeg", "image/webp"
    };

    public static bool IsAllowed(string? contentType, long sizeBytes) =>
        sizeBytes > 0 &&
        sizeBytes <= MaxSizeBytes &&
        contentType is not null &&
        Allowed.Contains(contentType.Split(';')[0].Trim());
}

public sealed class UploadIntakeFileHandler : ICommandHandler<UploadIntakeFileCommand, IntakeItemDto>
{
    private readonly IClientProjectsRepository _projects;
    private readonly IFileStorage _storage;

    public UploadIntakeFileHandler(IClientProjectsRepository projects, IFileStorage storage)
    {
        _projects = projects;
        _storage = storage;
    }

    public async Task<Result<IntakeItemDto>> Handle(UploadIntakeFileCommand command, CancellationToken cancellationToken)
    {
        if (!FileUploadRules.IsAllowed(command.ContentType, command.Content.LongLength))
            return Result.Failure<IntakeItemDto>(new Error("invalid_file", "Only PDF, PNG, JPG or WebP up to 5 MB are allowed."));
        var intake = await _projects.FindIntakeByTokenAsync(command.Token, cancellationToken);
        if (intake is null) return Result.Failure<IntakeItemDto>(ClientProjectsError.IntakeNotFound);
        if (intake.TokenExpiresAt is not null && intake.TokenExpiresAt < DateTimeOffset.UtcNow) return Result.Failure<IntakeItemDto>(ClientProjectsError.IntakeTokenExpired);
        if (intake.Status is "submitted" or "approved") return Result.Failure<IntakeItemDto>(ClientProjectsError.IntakeClosed);
        var item = await _projects.FindIntakeItemAsync(command.ItemId, cancellationToken);
        if (item is null || item.IntakeId != intake.Id) return Result.Failure<IntakeItemDto>(ClientProjectsError.IntakeItemNotFound);

        var file = await _storage.SaveAsync(command.Content, command.FileName, command.ContentType, "intake", command.Token, cancellationToken);
        await _storage.SaveChangesAsync(cancellationToken);
        item.Value = $"/api/public/files/{file.Id}?token={Uri.EscapeDataString(command.Token)}";
        item.Status = "received";
        if (intake.Status == "pending") intake.Status = "in_progress";
        await _projects.SaveChangesAsync(cancellationToken);
        return Result.Success(CreateClientProjectHandler.MapItem(item));
    }
}

public sealed class UploadReceiptFileHandler : ICommandHandler<UploadReceiptFileCommand, ReceiptDto>
{
    private readonly IFinalQuotesRepository _quotes;
    private readonly IFileStorage _storage;
    private readonly IEmailQueue _emailQueue;
    private readonly Microsoft.Extensions.Configuration.IConfiguration _configuration;

    public UploadReceiptFileHandler(IFinalQuotesRepository quotes, IFileStorage storage, IEmailQueue emailQueue, Microsoft.Extensions.Configuration.IConfiguration configuration)
    {
        _quotes = quotes;
        _storage = storage;
        _emailQueue = emailQueue;
        _configuration = configuration;
    }

    public async Task<Result<ReceiptDto>> Handle(UploadReceiptFileCommand command, CancellationToken cancellationToken)
    {
        if (!FileUploadRules.IsAllowed(command.ContentType, command.Content.LongLength))
            return Result.Failure<ReceiptDto>(FinalQuotesError.InvalidAmount);
        if (command.Amount <= 0) return Result.Failure<ReceiptDto>(FinalQuotesError.InvalidAmount);
        var quote = await _quotes.FindFinalQuoteByTokenAsync(command.Token, cancellationToken);
        if (quote is null) return Result.Failure<ReceiptDto>(FinalQuotesError.QuoteNotFound);
        if (FinalQuoteText.IsTokenExpired(quote, DateTimeOffset.UtcNow)) return Result.Failure<ReceiptDto>(FinalQuotesError.TokenExpired);
        if (quote.Status != FinalQuoteStatuses.SignedBoth)
            return Result.Failure<ReceiptDto>(new Error("final_quote_not_signed", "The quote must be signed by both parties before registering a receipt."));

        PaymentMilestone? milestone = null;
        if (command.MilestoneId is not null)
        {
            milestone = await _quotes.FindMilestoneAsync(command.MilestoneId.Value, cancellationToken);
            if (milestone is null || milestone.ClientProjectId != quote.ClientProjectId ||
                (milestone.FinalQuoteId is not null && milestone.FinalQuoteId != quote.Id))
                return Result.Failure<ReceiptDto>(FinalQuotesError.MilestoneNotFound);
            if (milestone.Status is "paid" or "waived")
                return Result.Failure<ReceiptDto>(FinalQuotesError.InvalidStatus);
            milestone.Status = "submitted";
        }

        var file = await _storage.SaveAsync(command.Content, command.FileName, command.ContentType, "receipt", command.Token, cancellationToken);
        await _storage.SaveChangesAsync(cancellationToken);
        var receipt = new PaymentReceipt
        {
            ClientProjectId = quote.ClientProjectId,
            FinalQuoteId = quote.Id,
            MilestoneId = milestone?.Id,
            Amount = Math.Round(command.Amount, 2),
            Reference = command.Reference?.Trim(),
            Link = $"/api/public/files/{file.Id}?token={Uri.EscapeDataString(command.Token)}"
        };
        await _quotes.AddReceiptAsync(receipt, cancellationToken);
        await _quotes.SaveChangesAsync(cancellationToken);

        var notifyTo = _configuration["Leads:NotifyEmail"];
        if (!string.IsNullOrWhiteSpace(notifyTo))
        {
            var html = EmailLayout.Wrap(
                "Comprobante de pago recibido",
                $"""
                <p><strong>Monto:</strong> ${receipt.Amount:N2} MXN</p>
                <p><strong>Referencia:</strong> {System.Net.WebUtility.HtmlEncode(receipt.Reference ?? "-")}</p>
                <p><strong>Archivo:</strong> {System.Net.WebUtility.HtmlEncode(file.FileName)}</p>
                """);
            await _emailQueue.EnqueueAsync(new EmailMessage(notifyTo, "Comprobante de pago recibido - GELYX Labs", html, "es"), cancellationToken);
        }

        return Result.Success(new ReceiptDto(receipt.Id, receipt.ClientProjectId, receipt.FinalQuoteId, receipt.MilestoneId, receipt.Amount, receipt.Reference, receipt.Link, receipt.Status, receipt.ReceivedAt, receipt.VerifiedAt));
    }
}

public sealed class GetPublicFileHandler : IQueryHandler<GetPublicFileQuery, FileContentDto>
{
    private readonly IFileStorage _storage;

    public GetPublicFileHandler(IFileStorage storage) => _storage = storage;

    public async Task<Result<FileContentDto>> Handle(GetPublicFileQuery query, CancellationToken cancellationToken)
    {
        var file = await _storage.FindAsync(query.Id, cancellationToken);
        if (file is null || string.IsNullOrWhiteSpace(file.AccessToken) || file.AccessToken != query.Token)
            return Result.Failure<FileContentDto>(new Error("file_not_found", "The file was not found."));
        return Result.Success(new FileContentDto(file.Content, file.FileName, file.ContentType));
    }
}
