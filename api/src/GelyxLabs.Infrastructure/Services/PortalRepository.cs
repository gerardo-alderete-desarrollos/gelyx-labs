namespace GelyxLabs.Infrastructure.Services;

using GelyxLabs.Application.Features.Portal;
using GelyxLabs.Domain.Entities;
using GelyxLabs.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

public sealed class PortalRepository(AppDbContext context) : IPortalRepository
{
    public Task<PortalUserInfo?> FindUserAsync(Guid userId, CancellationToken cancellationToken) =>
        context.Users
            .Where(user => user.Id == userId && !user.IsDeleted)
            .Select(user => new PortalUserInfo(user.Email!, user.FullName ?? user.Email!))
            .SingleOrDefaultAsync(cancellationToken);

    public async Task<IReadOnlyList<ClientProject>> GetProjectsForEmailAsync(string email, CancellationToken cancellationToken)
    {
        var normalized = email.ToLowerInvariant();
        return await (from lead in context.Leads
                      join project in context.ClientProjects on lead.Id equals project.LeadId
                      where lead.Email.ToLower() == normalized
                      orderby project.CreatedAt descending
                      select project).ToListAsync(cancellationToken);
    }

    public Task<ProjectIntake?> FindIntakeAsync(Guid projectId, CancellationToken cancellationToken) =>
        context.ProjectIntakes
            .Where(intake => intake.ClientProjectId == projectId)
            .OrderByDescending(intake => intake.CreatedAt)
            .FirstOrDefaultAsync(cancellationToken);

    public Task<FinalQuote?> FindLatestFinalQuoteAsync(Guid projectId, CancellationToken cancellationToken) =>
        context.FinalQuotes
            .Where(quote => quote.ClientProjectId == projectId)
            .OrderByDescending(quote => quote.CreatedAt)
            .FirstOrDefaultAsync(cancellationToken);

    public Task<NpsSurvey?> FindNpsAsync(Guid projectId, CancellationToken cancellationToken) =>
        context.NpsSurveys.SingleOrDefaultAsync(survey => survey.ClientProjectId == projectId, cancellationToken);

    public async Task<PortalAccountInfo?> FindAccountByEmailAsync(string email, CancellationToken cancellationToken)
    {
        var user = await context.Users
            .Where(candidate => candidate.Email == email && !candidate.IsDeleted)
            .Select(candidate => new { candidate.Id, candidate.Email })
            .FirstOrDefaultAsync(cancellationToken);
        if (user is null) return null;

        var hasPortalRole = await (from userRole in context.UserRoles
                                   join role in context.Roles on userRole.RoleId equals role.Id
                                   where userRole.UserId == user.Id && role.NormalizedName == ClientPortalRole.Name.ToUpperInvariant()
                                   select role.Id).AnyAsync(cancellationToken);
        return new PortalAccountInfo(user.Email!, hasPortalRole);
    }

    public async Task EnsureClientRoleAsync(CancellationToken cancellationToken)
    {
        var role = await context.Roles.SingleOrDefaultAsync(r => r.NormalizedName == ClientPortalRole.Name.ToUpperInvariant(), cancellationToken);
        if (role is null)
        {
            role = new AppRole
            {
                Name = ClientPortalRole.Name,
                NormalizedName = ClientPortalRole.Name.ToUpperInvariant(),
                Description = "Acceso al portal del cliente"
            };
            context.Roles.Add(role);
            await context.SaveChangesAsync(cancellationToken);
        }

        var permissionIds = await context.Permissions
            .Where(permission => permission.Key == "client-portal.access" || permission.Key == "client-portal.read")
            .Select(permission => permission.Id)
            .ToArrayAsync(cancellationToken);
        var assigned = await context.RolePermissions
            .Where(rolePermission => rolePermission.RoleId == role.Id && permissionIds.Contains(rolePermission.PermissionId))
            .Select(rolePermission => rolePermission.PermissionId)
            .ToArrayAsync(cancellationToken);

        foreach (var permissionId in permissionIds.Except(assigned))
        {
            context.RolePermissions.Add(new RolePermission { RoleId = role.Id, PermissionId = permissionId });
        }

        await context.SaveChangesAsync(cancellationToken);
    }
}
