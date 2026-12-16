namespace GelyxLabs.Infrastructure.Services;

using GelyxLabs.Application.Features.ClientProjects;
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
        var sixMonthsAgo = monthStart.AddMonths(-5);
        var grouped = await _context.Leads
            .Where(l => l.CreatedAt >= sixMonthsAgo)
            .GroupBy(l => new { l.CreatedAt.Year, l.CreatedAt.Month })
            .Select(g => new { g.Key.Year, g.Key.Month, Count = g.Count() })
            .ToListAsync(cancellationToken);
        var leadsByMonth = Enumerable.Range(0, 6)
            .Select(offset => sixMonthsAgo.AddMonths(offset))
            .Select(m => new MonthlyLeadsDto($"{m.Year}-{m.Month:00}", grouped.FirstOrDefault(g => g.Year == m.Year && g.Month == m.Month)?.Count ?? 0))
            .ToArray();

        // Payment metrics over the active plan of non-superseded quotes.
        var activeMilestones = await (
            from milestone in _context.PaymentMilestones
            join quote in _context.FinalQuotes on milestone.FinalQuoteId equals quote.Id into quoteJoin
            from quote in quoteJoin.DefaultIfEmpty()
            where quote == null || quote.Status != FinalQuoteStatuses.Superseded
            select new { milestone.Amount, milestone.Status, milestone.DueAt })
            .ToListAsync(cancellationToken);
        var payment = PaymentMetrics.FromMilestones(
            activeMilestones.Select(m => (m.Amount, m.Status, m.DueAt)), now);

        return new DashboardMetricsDto(
            NewLeads: await _context.Leads.CountAsync(l => l.Status == "new", cancellationToken),
            LeadsThisMonth: await _context.Leads.CountAsync(l => l.CreatedAt >= monthStart, cancellationToken),
            UpcomingMeetings: await _context.Meetings.CountAsync(m => m.Status == "confirmed" && m.StartsAt >= now && m.StartsAt <= weekAhead, cancellationToken),
            ActiveProjects: await _context.ClientProjects.CountAsync(p => p.Status != "done", cancellationToken),
            SignedQuotes: await _context.FinalQuotes.CountAsync(q => q.Status == "signed_both", cancellationToken),
            SignedQuotesTotal: await _context.FinalQuotes.Where(q => q.Status == "signed_both").SumAsync(q => q.Total, cancellationToken),
            PendingReceipts: await _context.PaymentReceipts.CountAsync(r => r.Status == "pending", cancellationToken),
            PendingIntakes: await _context.ProjectIntakes.CountAsync(i => i.Status != "approved", cancellationToken),
            LeadsByMonth: leadsByMonth,
            QuotesSent: await _context.FinalQuotes.CountAsync(q => q.SentAt != null, cancellationToken),
            ReceiptsVerified: await _context.PaymentReceipts.CountAsync(r => r.Status == "verified", cancellationToken),
            ProjectsStarted: await _context.ClientProjects.CountAsync(p => p.StartedAt != null, cancellationToken),
            InvoicedTotal: payment.InvoicedTotal,
            CollectedTotal: payment.CollectedTotal,
            PendingTotal: payment.PendingTotal,
            OverdueTotal: payment.OverdueTotal);
    }
}
