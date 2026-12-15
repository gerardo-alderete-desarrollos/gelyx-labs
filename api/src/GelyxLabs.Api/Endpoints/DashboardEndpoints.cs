namespace GelyxLabs.Api.Endpoints;

using GelyxLabs.Api.Authorization;
using GelyxLabs.Api.Common;
using GelyxLabs.Application.Abstractions.Dispatching;
using GelyxLabs.Application.Features.Dashboard;
using Microsoft.AspNetCore.Mvc;

public sealed class DashboardEndpoints : IEndpointGroup
{
    public void MapEndpoints(IEndpointRouteBuilder app)
    {
        var group = app.MapGroup("dashboard").WithTags("Dashboard");
        group.MapGet("", GetMetricsAsync).RequirePermission("leads.read");
        group.MapGet("search", SearchAsync).RequirePermission("leads.read");
    }

    private static async Task<IResult> SearchAsync([FromQuery] string? q, IDispatcher dispatcher, CancellationToken cancellationToken)
    {
        var result = await dispatcher.Send(new SearchQuery(q ?? string.Empty), cancellationToken);
        return Results.Ok(result.Value);
    }

    private static async Task<IResult> GetMetricsAsync(IDispatcher dispatcher, CancellationToken cancellationToken)
    {
        var result = await dispatcher.Send(new GetDashboardMetricsQuery(), cancellationToken);
        return Results.Ok(result.Value);
    }
}
