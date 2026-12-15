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
