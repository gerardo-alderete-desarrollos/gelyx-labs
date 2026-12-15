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

public sealed class GetPortalMeHandler(IPortalRepository repository, ICurrentUserService currentUser)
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
            items.Add(new PortalProjectDto(
                project.Id, project.Name, project.Folio, project.Status, project.CreatedAt,
                intake?.Token, quote?.Token, nps?.Token, quote?.Total, quote?.Status, nps?.Status));
        }

        return Result.Success(new PortalMeDto(user.Name, user.Email, items));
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
