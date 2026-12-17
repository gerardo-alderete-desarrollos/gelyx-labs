namespace GelyxLabs.Infrastructure.Services;

using GelyxLabs.Application.Features.ClientProjects;
using GelyxLabs.Domain.Entities;
using GelyxLabs.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

public sealed class ClientProjectsRepository : IClientProjectsRepository
{
    private readonly AppDbContext _context;

    public ClientProjectsRepository(AppDbContext context) => _context = context;

    public Task<Lead?> FindLeadAsync(Guid id, CancellationToken cancellationToken) =>
        _context.Leads.SingleOrDefaultAsync(l => l.Id == id, cancellationToken);

    public async Task AddProjectAsync(ClientProject project, CancellationToken cancellationToken) =>
        await _context.ClientProjects.AddAsync(project, cancellationToken);

    public async Task<GelyxLabs.Application.PagedResult<ClientProject>> GetProjectsAsync(string? status, string? search, int page, int pageSize, CancellationToken cancellationToken)
    {
        page = Math.Max(1, page);
        pageSize = Math.Clamp(pageSize, 1, 100);
        var query = _context.ClientProjects.AsNoTracking();
        if (!string.IsNullOrWhiteSpace(status)) query = query.Where(p => p.Status == status);
        if (!string.IsNullOrWhiteSpace(search))
        {
            var term = search.Trim().ToLower();
            query = query.Where(p => p.Name.ToLower().Contains(term) || (p.Folio != null && p.Folio.ToLower().Contains(term)));
        }
        var total = await query.CountAsync(cancellationToken);
        var items = await query.OrderByDescending(p => p.CreatedAt).Skip((page - 1) * pageSize).Take(pageSize).ToListAsync(cancellationToken);
        return GelyxLabs.Application.PagedResult<ClientProject>.Of(items, total, page, pageSize);
    }

    public Task<ClientProject?> FindProjectAsync(Guid id, CancellationToken cancellationToken) =>
        _context.ClientProjects.SingleOrDefaultAsync(p => p.Id == id, cancellationToken);

    public async Task AddIntakeAsync(ProjectIntake intake, CancellationToken cancellationToken) =>
        await _context.ProjectIntakes.AddAsync(intake, cancellationToken);

    public Task<ProjectIntake?> FindIntakeByProjectAsync(Guid projectId, CancellationToken cancellationToken) =>
        _context.ProjectIntakes.AsNoTracking().SingleOrDefaultAsync(i => i.ClientProjectId == projectId, cancellationToken);

    public Task<ProjectIntake?> FindIntakeForUpdateAsync(Guid projectId, CancellationToken cancellationToken) =>
        _context.ProjectIntakes.SingleOrDefaultAsync(i => i.ClientProjectId == projectId, cancellationToken);

    public Task<ProjectIntake?> FindIntakeByTokenAsync(string token, CancellationToken cancellationToken) =>
        _context.ProjectIntakes.SingleOrDefaultAsync(i => i.Token == token, cancellationToken);

    public async Task AddIntakeItemsAsync(IEnumerable<ProjectIntakeItem> items, CancellationToken cancellationToken) =>
        await _context.ProjectIntakeItems.AddRangeAsync(items, cancellationToken);

    public async Task<IReadOnlyList<ProjectIntakeItem>> GetIntakeItemsAsync(Guid intakeId, CancellationToken cancellationToken) =>
        await _context.ProjectIntakeItems.AsNoTracking().Where(i => i.IntakeId == intakeId).OrderBy(i => i.SortOrder).ToListAsync(cancellationToken);

    public Task<ProjectIntakeItem?> FindIntakeItemAsync(Guid id, CancellationToken cancellationToken) =>
        _context.ProjectIntakeItems.SingleOrDefaultAsync(i => i.Id == id, cancellationToken);

    public async Task<IReadOnlyList<ProjectIntake>> GetPendingIntakesAsync(CancellationToken cancellationToken) =>
        await _context.ProjectIntakes
            .Where(i => i.Status != "submitted" && i.Status != "approved")
            .OrderBy(i => i.CreatedAt)
            .Take(100)
            .ToListAsync(cancellationToken);

    public async Task<IReadOnlyList<ClientProject>> GetProjectsForLifecycleAsync(DateTimeOffset supportCutoff, CancellationToken cancellationToken) =>
        await _context.ClientProjects
            .Where(p => p.Status == "done" ||
                (p.Status == "support" && (p.SupportPlanName == null || p.SupportPlanName == "") && p.CompletedAt != null && p.CompletedAt <= supportCutoff))
            .OrderBy(p => p.CompletedAt)
            .Take(200)
            .ToListAsync(cancellationToken);

    public async Task<string> NextProjectFolioAsync(CancellationToken cancellationToken)
    {
        var number = await _context.Database
            .SqlQueryRaw<int>("SELECT nextval('client_project_folio_seq') AS \"Value\"")
            .SingleAsync(cancellationToken);
        return $"GLX-P-{DateTimeOffset.UtcNow.Year}-{number:0000}";
    }

    public Task SaveChangesAsync(CancellationToken cancellationToken) =>
        _context.SaveChangesAsync(cancellationToken);
}
