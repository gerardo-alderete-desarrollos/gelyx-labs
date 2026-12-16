namespace GelyxLabs.Application.Features.ClientProjects;

using GelyxLabs.Application.Abstractions.Audit;
using GelyxLabs.Application.Abstractions.Cqrs;
using GelyxLabs.Application.Abstractions.Payments;
using GelyxLabs.Application.Features.Portal;
using GelyxLabs.Domain.Common;
using GelyxLabs.Domain.Entities;
using Microsoft.Extensions.Configuration;

public sealed record PaymentLinkDto(string PreferenceId, string InitPoint);
public sealed record CreateQuoteMilestonePaymentCommand(string Token, Guid MilestoneId) : ICommand<PaymentLinkDto>;
public sealed record CreatePortalMilestonePaymentCommand(Guid ProjectId, Guid MilestoneId) : ICommand<PaymentLinkDto>;
public sealed record CreateAdminMilestonePaymentCommand(Guid MilestoneId) : ICommand<PaymentLinkDto>;

internal static class PaymentLinks
{
    public static async Task<Result<PaymentLinkDto>> CreateAsync(
        IFinalQuotesRepository repository,
        IPaymentProvider provider,
        IConfiguration configuration,
        FinalQuote? quote,
        Guid projectId,
        Guid milestoneId,
        string? payerEmail,
        CancellationToken cancellationToken)
    {
        if (quote is null) return Result.Failure<PaymentLinkDto>(FinalQuotesError.QuoteNotFound);
        if (quote.Status != FinalQuoteStatuses.SignedBoth)
            return Result.Failure<PaymentLinkDto>(FinalQuotesError.NotSigned);

        var milestone = await repository.FindMilestoneAsync(milestoneId, cancellationToken);
        if (milestone is null || milestone.ClientProjectId != projectId ||
            (milestone.FinalQuoteId is not null && milestone.FinalQuoteId != quote.Id))
            return Result.Failure<PaymentLinkDto>(FinalQuotesError.MilestoneNotFound);
        if (milestone.Status is "paid" or "waived")
            return Result.Failure<PaymentLinkDto>(FinalQuotesError.InvalidStatus);

        var project = await repository.FindProjectAsync(projectId, cancellationToken);
        if (project is null) return Result.Failure<PaymentLinkDto>(FinalQuotesError.ProjectNotFound);

        var baseUrl = (configuration["Web:PublicBaseUrl"] ?? "https://gelyxs-labs.vercel.app").TrimEnd('/');
        var webhookUrl = configuration["MercadoPago:WebhookUrl"] ?? "https://gelyx-labs-api.onrender.com/api/v1/public/payments/mercadopago";
        var backUrl = $"{baseUrl}/firma/{quote.Token}";
        try
        {
            var preference = await provider.CreatePreferenceAsync(new PaymentPreferenceRequest(
                milestone.Id,
                $"{milestone.Concept} · {project.Name}",
                milestone.Amount,
                payerEmail,
                webhookUrl,
                $"{backUrl}?pago=exitoso",
                $"{backUrl}?pago=pendiente",
                $"{backUrl}?pago=error"), cancellationToken);
            return Result.Success(new PaymentLinkDto(preference.PreferenceId, preference.InitPoint));
        }
        catch (HttpRequestException)
        {
            return Result.Failure<PaymentLinkDto>(FinalQuotesError.PaymentProviderUnavailable);
        }
    }
}

public sealed class CreateQuoteMilestonePaymentHandler(
    IFinalQuotesRepository repository,
    IPaymentProvider provider,
    IConfiguration configuration,
    IAuditLogger auditLogger) : ICommandHandler<CreateQuoteMilestonePaymentCommand, PaymentLinkDto>
{
    public async Task<Result<PaymentLinkDto>> Handle(CreateQuoteMilestonePaymentCommand command, CancellationToken cancellationToken)
    {
        var quote = await repository.FindFinalQuoteByTokenAsync(command.Token, cancellationToken);
        if (quote is null) return Result.Failure<PaymentLinkDto>(FinalQuotesError.QuoteNotFound);
        if (FinalQuoteText.IsTokenExpired(quote, DateTimeOffset.UtcNow))
            return Result.Failure<PaymentLinkDto>(FinalQuotesError.TokenExpired);

        var project = await repository.FindProjectAsync(quote.ClientProjectId, cancellationToken);
        var lead = project?.LeadId is null ? null : await repository.FindLeadAsync(project.LeadId.Value, cancellationToken);
        var result = await PaymentLinks.CreateAsync(repository, provider, configuration, quote, quote.ClientProjectId,
            command.MilestoneId, lead?.Email, cancellationToken);
        if (result.IsSuccess)
        {
            await auditLogger.LogAsync("payment_link.created", "payment_milestone", command.MilestoneId.ToString(),
                new Dictionary<string, object?> { ["milestoneId"] = command.MilestoneId, ["quoteId"] = quote.Id, ["provider"] = "mercadopago" }, cancellationToken);
        }
        return result;
    }
}

public sealed class CreatePortalMilestonePaymentHandler(
    IPortalRepository portalRepository,
    IFinalQuotesRepository repository,
    IPaymentProvider provider,
    IConfiguration configuration,
    IAuditLogger auditLogger,
    GelyxLabs.Application.Abstractions.Security.ICurrentUserService currentUser) : ICommandHandler<CreatePortalMilestonePaymentCommand, PaymentLinkDto>
{
    public async Task<Result<PaymentLinkDto>> Handle(CreatePortalMilestonePaymentCommand command, CancellationToken cancellationToken)
    {
        if (currentUser.UserId is not { } userId) return Result.Failure<PaymentLinkDto>(PortalError.Unauthorized);
        var user = await portalRepository.FindUserAsync(userId, cancellationToken);
        if (user is null) return Result.Failure<PaymentLinkDto>(PortalError.Unauthorized);
        var projects = await portalRepository.GetProjectsForEmailAsync(user.Email, cancellationToken);
        if (projects.All(project => project.Id != command.ProjectId))
            return Result.Failure<PaymentLinkDto>(PortalError.ProjectNotFound);

        var quote = await portalRepository.FindLatestFinalQuoteAsync(command.ProjectId, cancellationToken);
        var result = await PaymentLinks.CreateAsync(repository, provider, configuration, quote, command.ProjectId,
            command.MilestoneId, user.Email, cancellationToken);
        if (result.IsSuccess)
        {
            await auditLogger.LogAsync("payment_link.created", "payment_milestone", command.MilestoneId.ToString(),
                new Dictionary<string, object?> { ["milestoneId"] = command.MilestoneId, ["projectId"] = command.ProjectId, ["provider"] = "mercadopago" }, cancellationToken);
        }
        return result;
    }
}

public sealed class CreateAdminMilestonePaymentHandler(
    IFinalQuotesRepository repository,
    IPaymentProvider provider,
    IConfiguration configuration,
    IAuditLogger auditLogger) : ICommandHandler<CreateAdminMilestonePaymentCommand, PaymentLinkDto>
{
    public async Task<Result<PaymentLinkDto>> Handle(CreateAdminMilestonePaymentCommand command, CancellationToken cancellationToken)
    {
        var milestone = await repository.FindMilestoneAsync(command.MilestoneId, cancellationToken);
        if (milestone is null) return Result.Failure<PaymentLinkDto>(FinalQuotesError.MilestoneNotFound);
        var quote = milestone.FinalQuoteId is null
            ? (await repository.GetFinalQuotesAsync(milestone.ClientProjectId, cancellationToken)).FirstOrDefault(q => q.Status != FinalQuoteStatuses.Superseded)
            : await repository.FindFinalQuoteAsync(milestone.FinalQuoteId.Value, cancellationToken);
        var project = await repository.FindProjectAsync(milestone.ClientProjectId, cancellationToken);
        var lead = project?.LeadId is null ? null : await repository.FindLeadAsync(project.LeadId.Value, cancellationToken);
        var result = await PaymentLinks.CreateAsync(repository, provider, configuration, quote, milestone.ClientProjectId,
            command.MilestoneId, lead?.Email, cancellationToken);
        if (result.IsSuccess)
        {
            await auditLogger.LogAsync("payment_link.created", "payment_milestone", command.MilestoneId.ToString(),
                new Dictionary<string, object?> { ["milestoneId"] = command.MilestoneId, ["projectId"] = milestone.ClientProjectId, ["provider"] = "mercadopago" }, cancellationToken);
        }
        return result;
    }
}
