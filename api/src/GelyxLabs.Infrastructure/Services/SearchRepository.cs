namespace GelyxLabs.Infrastructure.Services;

using GelyxLabs.Application.Features.Dashboard;
using GelyxLabs.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

public sealed class SearchRepository : ISearchRepository
{
    private const int PerGroup = 5;
    private readonly AppDbContext _context;

    public SearchRepository(AppDbContext context) => _context = context;

    public async Task<SearchResultsDto> SearchAsync(string term, CancellationToken cancellationToken)
    {
        var like = $"%{term.ToLower()}%";

        var leads = await _context.Leads.AsNoTracking()
            .Where(l => EF.Functions.ILike(l.Name, like) || EF.Functions.ILike(l.Email, like) || (l.Company != null && EF.Functions.ILike(l.Company, like)))
            .OrderByDescending(l => l.CreatedAt)
            .Take(PerGroup)
            .Select(l => new SearchHitDto(l.Id.ToString(), l.Name, l.Email + " · " + l.Status, "lead", "/dashboard/leads"))
            .ToListAsync(cancellationToken);

        var projects = await _context.ClientProjects.AsNoTracking()
            .Where(p => EF.Functions.ILike(p.Name, like) || (p.Folio != null && EF.Functions.ILike(p.Folio, like)))
            .OrderByDescending(p => p.CreatedAt)
            .Take(PerGroup)
            .Select(p => new SearchHitDto(p.Id.ToString(), p.Name, (p.Folio ?? "") + " · " + p.Status, "client-project", "/dashboard/client-projects"))
            .ToListAsync(cancellationToken);

        var meetings = await _context.Meetings.AsNoTracking()
            .Where(m => EF.Functions.ILike(m.AttendeeName, like) || EF.Functions.ILike(m.AttendeeEmail, like))
            .OrderByDescending(m => m.StartsAt)
            .Take(PerGroup)
            .Select(m => new SearchHitDto(m.Id.ToString(), m.AttendeeName, m.AttendeeEmail + " · " + m.Status, "meeting", "/dashboard/meetings"))
            .ToListAsync(cancellationToken);

        return new SearchResultsDto(leads, projects, meetings);
    }
}
