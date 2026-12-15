namespace GelyxLabs.Api.Endpoints;

using GelyxLabs.Api.Common;
using GelyxLabs.Infrastructure.Persistence;

public class HealthEndpoints : EndpointGroupBase
{
    public override void MapEndpoints(IEndpointRouteBuilder app)
    {
        var group = app.MapGroup("health").WithTags("Health");
        group.MapGet("/", CheckAsync);
    }

    /// <summary>
    /// Render (and any uptime monitor) uses this endpoint: the API only reports
    /// healthy when the database answers, so a database outage triggers alerts.
    /// </summary>
    private static async Task<IResult> CheckAsync(AppDbContext context, CancellationToken cancellationToken)
    {
        var databaseUp = await context.Database.CanConnectAsync(cancellationToken);
        var payload = new
        {
            status = databaseUp ? "healthy" : "unhealthy",
            database = databaseUp ? "connected" : "unavailable",
            timestamp = DateTimeOffset.UtcNow
        };

        return databaseUp
            ? Results.Ok(payload)
            : Results.Json(payload, statusCode: StatusCodes.Status503ServiceUnavailable);
    }
}
