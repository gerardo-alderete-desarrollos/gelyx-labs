namespace GelyxLabs.Infrastructure.Services;

using GelyxLabs.Application.Features.Leads;
using GelyxLabs.Domain.Entities;
using GelyxLabs.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

public sealed class LeadsRepository : ILeadsRepository
{
    private readonly AppDbContext _context;

    public LeadsRepository(AppDbContext context) => _context = context;

    public async Task<LeadDto> AddAsync(Lead lead, CancellationToken cancellationToken)
    {
        await _context.Leads.AddAsync(lead, cancellationToken);
        await _context.SaveChangesAsync(cancellationToken);
        return Map(lead);
    }

    public async Task<GelyxLabs.Application.PagedResult<LeadDto>> GetLeadsAsync(string? status, string? search, int page, int pageSize, CancellationToken cancellationToken)
    {
        page = Math.Max(1, page);
        pageSize = Math.Clamp(pageSize, 1, 100);
        var query = _context.Leads.AsNoTracking();
        if (!string.IsNullOrWhiteSpace(status)) query = query.Where(l => l.Status == status);
        if (!string.IsNullOrWhiteSpace(search))
        {
            var term = search.Trim().ToLower();
            query = query.Where(l =>
                l.Name.ToLower().Contains(term) ||
                l.Email.ToLower().Contains(term) ||
                (l.Company != null && l.Company.ToLower().Contains(term)) ||
                (l.Phone != null && l.Phone.Contains(term)));
        }
        var total = await query.CountAsync(cancellationToken);
        var items = await query.OrderByDescending(l => l.CreatedAt)
            .Skip((page - 1) * pageSize)
            .Take(pageSize)
            .ToListAsync(cancellationToken);
        return GelyxLabs.Application.PagedResult<LeadDto>.Of(items.Select(Map).ToArray(), total, page, pageSize);
    }

    public async Task<LeadDto?> GetLeadAsync(Guid id, CancellationToken cancellationToken)
    {
        var lead = await _context.Leads.AsNoTracking().SingleOrDefaultAsync(l => l.Id == id, cancellationToken);
        return lead is null ? null : Map(lead);
    }

    public async IAsyncEnumerable<LeadDto> ExportLeadsAsync([System.Runtime.CompilerServices.EnumeratorCancellation] CancellationToken cancellationToken)
    {
        var query = _context.Leads.AsNoTracking().OrderByDescending(l => l.CreatedAt).Take(10_000).AsAsyncEnumerable();
        await foreach (var lead in query.WithCancellation(cancellationToken))
        {
            yield return Map(lead);
        }
    }

    public Task<Lead?> FindByIdAsync(Guid id, CancellationToken cancellationToken) =>
        _context.Leads.SingleOrDefaultAsync(l => l.Id == id, cancellationToken);

    public Task SaveChangesAsync(CancellationToken cancellationToken) =>
        _context.SaveChangesAsync(cancellationToken);

    public Task DeleteAsync(Lead lead, CancellationToken cancellationToken)
    {
        _context.Leads.Remove(lead);
        return Task.CompletedTask;
    }

    public async Task AddActivityAsync(LeadActivity activity, CancellationToken cancellationToken) =>
        await _context.LeadActivities.AddAsync(activity, cancellationToken);

    public async Task<IReadOnlyList<LeadActivity>> GetActivitiesAsync(Guid leadId, CancellationToken cancellationToken) =>
        await _context.LeadActivities.AsNoTracking()
            .Where(a => a.LeadId == leadId)
            .OrderByDescending(a => a.CreatedAt)
            .Take(200)
            .ToListAsync(cancellationToken);

    private static LeadDto Map(Lead l) => new(
        l.Id, l.Name, l.Email, l.Phone, l.Company, l.Service, l.Budget, l.Message,
        l.Status, l.Notes, l.CreatedAt, l.ContactedAt, l.RespondedAt, l.ResponseChannel,
        l.ProjectType, l.Timeline, l.PreferredContact, l.MeetingRequested, l.MeetingAt, l.MeetingStatus, l.Source,
        l.QuoteJson, l.QuoteTotal, l.ResponseSubject, l.ResponseBody);
}
