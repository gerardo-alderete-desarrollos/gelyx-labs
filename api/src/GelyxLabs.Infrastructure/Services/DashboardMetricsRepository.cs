namespace GelyxLabs.Infrastructure.Services;

using GelyxLabs.Application.Features.Dashboard;
using GelyxLabs.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

public sealed class DashboardMetricsRepository : IDashboardMetricsRepository
{
    private readonly AppDbContext _context;

    public DashboardMetricsRepository(AppDbContext context) => _context = context;

    public async Task<DashboardMetricsDto> GetMetricsAsync(DateTimeOffset now, CancellationToken cancellationToken)
    {
        var monthStart = new DateTimeOffset(now.Year, now.Month, 1, 0, 0, 0, TimeSpan.Zero);
        var weekAhead = now.AddDays(7);

        return new DashboardMetricsDto(
            NewLeads: await _context.Leads.CountAsync(l => l.Status == "new", cancellationToken),
            LeadsThisMonth: await _context.Leads.CountAsync(l => l.CreatedAt >= monthStart, cancellationToken),
            UpcomingMeetings: await _context.Meetings.CountAsync(m => m.Status == "confirmed" && m.StartsAt >= now && m.StartsAt <= weekAhead, cancellationToken),
            ActiveProjects: await _context.ClientProjects.CountAsync(p => p.Status != "done", cancellationToken),
            SignedQuotes: await _context.FinalQuotes.CountAsync(q => q.Status == "signed_both", cancellationToken),
            SignedQuotesTotal: await _context.FinalQuotes.Where(q => q.Status == "signed_both").SumAsync(q => q.Total, cancellationToken),
            PendingReceipts: await _context.PaymentReceipts.CountAsync(r => r.Status == "pending", cancellationToken),
            PendingIntakes: await _context.ProjectIntakes.CountAsync(i => i.Status != "approved", cancellationToken));
    }
}
