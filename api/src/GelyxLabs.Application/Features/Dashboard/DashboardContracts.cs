namespace GelyxLabs.Application.Features.Dashboard;

using GelyxLabs.Application.Abstractions.Cqrs;

public sealed record GetDashboardMetricsQuery : IQuery<DashboardMetricsDto>;

public sealed record MonthlyLeadsDto(string Month, int Count);

public sealed record DashboardMetricsDto(
    int NewLeads,
    int LeadsThisMonth,
    int UpcomingMeetings,
    int ActiveProjects,
    int SignedQuotes,
    decimal SignedQuotesTotal,
    int PendingReceipts,
    int PendingIntakes,
    IReadOnlyList<MonthlyLeadsDto>? LeadsByMonth = null,
    int QuotesSent = 0,
    int ReceiptsVerified = 0,
    int ProjectsStarted = 0,
    decimal InvoicedTotal = 0,
    decimal CollectedTotal = 0,
    decimal PendingTotal = 0,
    decimal OverdueTotal = 0);

public sealed record SearchQuery(string Term) : IQuery<SearchResultsDto>;

public sealed record SearchHitDto(string Id, string Title, string Subtitle, string Kind, string Href);

public sealed record SearchResultsDto(
    IReadOnlyList<SearchHitDto> Leads,
    IReadOnlyList<SearchHitDto> ClientProjects,
    IReadOnlyList<SearchHitDto> Meetings);

public interface ISearchRepository
{
    Task<SearchResultsDto> SearchAsync(string term, CancellationToken cancellationToken);
}

public interface IDashboardMetricsRepository
{
    Task<DashboardMetricsDto> GetMetricsAsync(DateTimeOffset now, CancellationToken cancellationToken);
}
