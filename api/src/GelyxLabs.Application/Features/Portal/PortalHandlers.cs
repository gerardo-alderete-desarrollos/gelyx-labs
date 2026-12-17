namespace GelyxLabs.Application.Features.Portal;

using GelyxLabs.Application.Abstractions.Audit;
using GelyxLabs.Application.Abstractions.Cqrs;
using GelyxLabs.Application.Abstractions.Email;
using GelyxLabs.Application.Abstractions.Security;
using GelyxLabs.Application.Features.ClientProjects;
using GelyxLabs.Domain.Common;
using GelyxLabs.Domain.Entities;
using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.Configuration;

public sealed class GetPortalMeHandler(IPortalRepository repository, IFinalQuotesRepository finalQuotes, ICurrentUserService currentUser)
    : IQueryHandler<GetPortalMeQuery, PortalMeDto>
{
    public async Task<Result<PortalMeDto>> Handle(GetPortalMeQuery query, CancellationToken cancellationToken)
    {
        if (currentUser.UserId is not { } userId) return Result.Failure<PortalMeDto>(PortalError.Unauthorized);

        var user = await repository.FindUserAsync(userId, cancellationToken);
        if (user is null) return Result.Failure<PortalMeDto>(PortalError.Unauthorized);

        var projects = await repository.GetProjectsForEmailAsync(user.Email, cancellationToken);
        var items = new List<PortalProjectDto>();
        foreach (var project in projects)
        {
            var intake = await repository.FindIntakeAsync(project.Id, cancellationToken);
            var quote = await repository.FindLatestFinalQuoteAsync(project.Id, cancellationToken);
            var nps = await repository.FindNpsAsync(project.Id, cancellationToken);
            var milestones = await finalQuotes.GetMilestonesAsync(project.Id, cancellationToken);
            items.Add(new PortalProjectDto(
                project.Id, project.Name, project.Folio, project.Status, project.CreatedAt,
                intake?.Token, quote?.Token, nps?.Token, quote?.Total, quote?.Status, nps?.Status,
                milestones.Select(milestone => new PortalMilestoneDto(
                    milestone.Id, milestone.Concept, milestone.Percentage, milestone.Amount,
                    milestone.Status, milestone.DueAt, milestone.PaidAt)).ToArray()));
        }

        return Result.Success(new PortalMeDto(user.Name, user.Email, items));
    }
}

public sealed class GetPortalAccessHandler(
    IPortalRepository portalRepository,
    IClientProjectsRepository projectsRepository) : IQueryHandler<GetPortalAccessQuery, PortalAccessDto>
{
    public async Task<Result<PortalAccessDto>> Handle(GetPortalAccessQuery query, CancellationToken cancellationToken)
    {
        var project = await projectsRepository.FindProjectAsync(query.ClientProjectId, cancellationToken);
        if (project is null) return Result.Failure<PortalAccessDto>(ClientProjectsError.ProjectNotFound);

        var lead = project.LeadId is null ? null : await projectsRepository.FindLeadAsync(project.LeadId.Value, cancellationToken);
        if (lead is null || string.IsNullOrWhiteSpace(lead.Email))
            return Result.Success(new PortalAccessDto(null, false, false));

        var account = await portalRepository.FindAccountByEmailAsync(lead.Email, cancellationToken);
        return Result.Success(new PortalAccessDto(lead.Email, account is not null, account?.HasPortalRole ?? false));
    }
}

public sealed class InvitePortalUserHandler(
    IPortalRepository portalRepository,
    IClientProjectsRepository projectsRepository,
    UserManager<AppUser> userManager,
    IEmailQueue emailQueue,
    IConfiguration configuration,
    IAuditLogger auditLogger) : ICommandHandler<InvitePortalUserCommand, PortalInviteDto>
{
    public async Task<Result<PortalInviteDto>> Handle(InvitePortalUserCommand command, CancellationToken cancellationToken)
    {
        var project = await projectsRepository.FindProjectAsync(command.ClientProjectId, cancellationToken);
        if (project is null) return Result.Failure<PortalInviteDto>(ClientProjectsError.ProjectNotFound);

        var lead = project.LeadId is null ? null : await projectsRepository.FindLeadAsync(project.LeadId.Value, cancellationToken);
        if (lead is null || string.IsNullOrWhiteSpace(lead.Email))
            return Result.Failure<PortalInviteDto>(PortalError.LeadEmailRequired);

        var user = await userManager.FindByEmailAsync(lead.Email);
        var created = false;
        if (user is null)
        {
            user = new AppUser
            {
                UserName = lead.Email,
                Email = lead.Email,
                EmailConfirmed = true,
                FullName = lead.Name,
                IsActive = true
            };
            var create = await userManager.CreateAsync(user, $"Portal{Guid.NewGuid():N}1aA");
            if (!create.Succeeded) return Result.Failure<PortalInviteDto>(PortalError.UserCreateFailed);
            created = true;
        }

        await portalRepository.EnsureClientRoleAsync(cancellationToken);
        if (!await userManager.IsInRoleAsync(user, ClientPortalRole.Name))
        {
            var assign = await userManager.AddToRoleAsync(user, ClientPortalRole.Name);
            if (!assign.Succeeded) return Result.Failure<PortalInviteDto>(PortalError.UserCreateFailed);
        }

        var token = await userManager.GeneratePasswordResetTokenAsync(user);
        var encodedToken = Convert.ToBase64String(System.Text.Encoding.UTF8.GetBytes(token));
        var baseUrl = (configuration["Web:PublicBaseUrl"] ?? "https://gelyxs-labs.vercel.app").TrimEnd('/');
        var link = $"{baseUrl}/reset-password?email={Uri.EscapeDataString(lead.Email)}&token={Uri.EscapeDataString(encodedToken)}";
        var html = EmailLayout.Wrap(
            "Tu acceso al portal de GELYX Labs",
            $"""
            <p>Hola {System.Net.WebUtility.HtmlEncode(lead.Name)}:</p>
            <p>Ya puedes seguir tus proyectos, cotizaciones y encuestas desde el portal del cliente.</p>
            <p>Crea tu contraseña con el botón y después entra a <a href="{baseUrl}/portal">{baseUrl}/portal</a>.</p>
            """,
            "Crear mi contraseña", link);
        await emailQueue.EnqueueAsync(
            new EmailMessage(lead.Email, "Tu acceso al portal - GELYX Labs", html, "es"),
            cancellationToken);
        await auditLogger.LogAsync("client_portal.invited", "client_project", project.Id.ToString(),
            new Dictionary<string, object?> { ["email"] = lead.Email, ["created"] = created }, cancellationToken);

        return Result.Success(new PortalInviteDto(lead.Email, created));
    }
}

public sealed class RegisterPortalReceiptHandler(
    IPortalRepository portalRepository,
    IFinalQuotesRepository quotes,
    IFileStorage storage,
    IEmailQueue emailQueue,
    IConfiguration configuration,
    IAuditLogger auditLogger,
    ICurrentUserService currentUser) : ICommandHandler<RegisterPortalReceiptCommand, ReceiptDto>
{
    public async Task<Result<ReceiptDto>> Handle(RegisterPortalReceiptCommand command, CancellationToken cancellationToken)
    {
        if (currentUser.UserId is not { } userId) return Result.Failure<ReceiptDto>(PortalError.Unauthorized);
        var user = await portalRepository.FindUserAsync(userId, cancellationToken);
        if (user is null) return Result.Failure<ReceiptDto>(PortalError.Unauthorized);

        var projects = await portalRepository.GetProjectsForEmailAsync(user.Email, cancellationToken);
        if (projects.All(project => project.Id != command.ProjectId))
            return Result.Failure<ReceiptDto>(PortalError.ProjectNotFound);

        if (command.Amount <= 0) return Result.Failure<ReceiptDto>(FinalQuotesError.InvalidAmount);

        var quote = await portalRepository.FindLatestFinalQuoteAsync(command.ProjectId, cancellationToken);
        if (quote is null) return Result.Failure<ReceiptDto>(FinalQuotesError.QuoteNotFound);
        if (quote.Status != FinalQuoteStatuses.SignedBoth)
            return Result.Failure<ReceiptDto>(FinalQuotesError.NotSigned);

        PaymentMilestone? milestone = null;
        if (command.MilestoneId is not null)
        {
            milestone = await quotes.FindMilestoneAsync(command.MilestoneId.Value, cancellationToken);
            if (milestone is null || milestone.ClientProjectId != command.ProjectId ||
                (milestone.FinalQuoteId is not null && milestone.FinalQuoteId != quote.Id))
                return Result.Failure<ReceiptDto>(FinalQuotesError.MilestoneNotFound);
            if (milestone.Status is "paid" or "waived")
                return Result.Failure<ReceiptDto>(FinalQuotesError.InvalidStatus);
            milestone.Status = "submitted";
        }

        var link = command.Link?.Trim();
        StoredFile? file = null;
        if (command.Content is not null)
        {
            if (!FileUploadRules.IsAllowed(command.ContentType ?? "", command.Content.LongLength))
                return Result.Failure<ReceiptDto>(FinalQuotesError.InvalidAmount);
            file = await storage.SaveAsync(command.Content, command.FileName ?? "comprobante", command.ContentType ?? "application/octet-stream", "receipt", quote.Token, cancellationToken);
            await storage.SaveChangesAsync(cancellationToken);
            link = $"/api/public/files/{file.Id}?token={Uri.EscapeDataString(quote.Token)}";
        }

        var receipt = new PaymentReceipt
        {
            ClientProjectId = command.ProjectId,
            FinalQuoteId = quote.Id,
            MilestoneId = milestone?.Id,
            Amount = Math.Round(command.Amount, 2),
            Reference = command.Reference?.Trim(),
            Link = link
        };
        await quotes.AddReceiptAsync(receipt, cancellationToken);
        await quotes.SaveChangesAsync(cancellationToken);

        var notifyTo = configuration["Leads:NotifyEmail"];
        if (!string.IsNullOrWhiteSpace(notifyTo))
        {
            var html = EmailLayout.Wrap(
                "Comprobante de pago recibido",
                $"""
                <p><strong>Cliente:</strong> {System.Net.WebUtility.HtmlEncode(user.Name)} ({System.Net.WebUtility.HtmlEncode(user.Email)})</p>
                <p><strong>Monto:</strong> ${receipt.Amount:N2} MXN</p>
                <p><strong>Hito:</strong> {System.Net.WebUtility.HtmlEncode(milestone?.Concept ?? "-")}</p>
                <p><strong>Referencia:</strong> {System.Net.WebUtility.HtmlEncode(receipt.Reference ?? "-")}</p>
                <p><strong>Archivo:</strong> {System.Net.WebUtility.HtmlEncode(file?.FileName ?? "-")}</p>
                """);
            await emailQueue.EnqueueAsync(new EmailMessage(notifyTo, "Comprobante de pago recibido - GELYX Labs", html, "es"), cancellationToken);
        }

        await auditLogger.LogAsync("portal.receipt_registered", "payment_receipt", receipt.Id.ToString(),
            new Dictionary<string, object?> { ["projectId"] = command.ProjectId, ["milestoneId"] = milestone?.Id, ["amount"] = receipt.Amount }, cancellationToken);

        return Result.Success(new ReceiptDto(receipt.Id, receipt.ClientProjectId, receipt.FinalQuoteId, receipt.MilestoneId,
            receipt.Amount, receipt.Reference, receipt.Link, receipt.Status, receipt.ReceivedAt, receipt.VerifiedAt));
    }
}
