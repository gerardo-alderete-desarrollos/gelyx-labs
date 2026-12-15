namespace GelyxLabs.Application.Features.Dashboard;

using GelyxLabs.Application.Abstractions.Cqrs;
using GelyxLabs.Domain.Common;

public sealed class GetDashboardMetricsHandler : IQueryHandler<GetDashboardMetricsQuery, DashboardMetricsDto>
{
    private readonly IDashboardMetricsRepository _repository;

    public GetDashboardMetricsHandler(IDashboardMetricsRepository repository) => _repository = repository;

    public async Task<Result<DashboardMetricsDto>> Handle(GetDashboardMetricsQuery query, CancellationToken cancellationToken) =>
        Result.Success(await _repository.GetMetricsAsync(DateTimeOffset.UtcNow, cancellationToken));
}

public sealed class SearchHandler : IQueryHandler<SearchQuery, SearchResultsDto>
{
    private readonly ISearchRepository _repository;

    public SearchHandler(ISearchRepository repository) => _repository = repository;

    public async Task<Result<SearchResultsDto>> Handle(SearchQuery query, CancellationToken cancellationToken)
    {
        var term = query.Term?.Trim() ?? string.Empty;
        if (term.Length < 2)
            return Result.Success(new SearchResultsDto([], [], []));
        return Result.Success(await _repository.SearchAsync(term, cancellationToken));
    }
}
