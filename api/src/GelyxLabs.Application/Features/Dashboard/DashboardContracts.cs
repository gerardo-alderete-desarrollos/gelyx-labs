namespace GelyxLabs.Application.Features.Dashboard;

using GelyxLabs.Application.Abstractions.Cqrs;

public sealed record GetDashboardMetricsQuery : IQuery<DashboardMetricsDto>;

public sealed record DashboardMetricsDto(
    int NewLeads,
    int LeadsThisMonth,
    int UpcomingMeetings,
    int ActiveProjects,
    int SignedQuotes,
    decimal SignedQuotesTotal,
    int PendingReceipts,
    int PendingIntakes);

public interface IDashboardMetricsRepository
{
    Task<DashboardMetricsDto> GetMetricsAsync(DateTimeOffset now, CancellationToken cancellationToken);
}
