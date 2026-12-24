namespace GelyxLabs.Api.Services.GelyxAi;

using GelyxLabs.Application.Features.GelyxAi;
using GelyxLabs.Application.Features.Notifications;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

/// <summary>
/// Alerts the team once per day when the estimated AI cost of the day exceeds the configured
/// threshold (<c>Ai:DailyCostAlertUsd</c>). With free models the estimated cost is zero.
/// </summary>
public sealed class AiCostAlertService : BackgroundService
{
    private static readonly TimeSpan Interval = TimeSpan.FromHours(1);

    private readonly IServiceProvider _services;
    private readonly IConfiguration _configuration;
    private readonly ILogger<AiCostAlertService> _logger;
    private DateOnly? _lastAlertDate;

    public AiCostAlertService(IServiceProvider services, IConfiguration configuration, ILogger<AiCostAlertService> logger)
    {
        _services = services;
        _configuration = configuration;
        _logger = logger;
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        using var timer = new PeriodicTimer(Interval);
        do
        {
            try
            {
                await CheckAsync(stoppingToken);
            }
            catch (Exception exception) when (exception is not OperationCanceledException)
            {
                _logger.LogError(exception, "Gelyx AI cost alert check failed");
            }
        }
        while (await timer.WaitForNextTickAsync(stoppingToken));
    }

    private async Task CheckAsync(CancellationToken cancellationToken)
    {
        var threshold = _configuration.GetValue("Ai:DailyCostAlertUsd", 10m);
        if (threshold <= 0) return;
        var today = DateOnly.FromDateTime(DateTime.UtcNow);
        if (_lastAlertDate == today) return;

        using var scope = _services.CreateScope();
        var workspace = scope.ServiceProvider.GetRequiredService<IWorkspaceContext>();
        var repository = scope.ServiceProvider.GetRequiredService<IGelyxAiRepository>();
        var notifications = scope.ServiceProvider.GetRequiredService<INotificationService>();
        var workspaceId = await workspace.GetWorkspaceIdAsync(cancellationToken);
        // Npgsql requires a zero offset for timestamptz parameters; DateTimeOffset.UtcNow.Date
        // yields a DateTime with Unspecified kind that would pick up the machine's local offset.
        var since = new DateTimeOffset(DateTime.UtcNow.Date, TimeSpan.Zero);
        var metrics = await repository.GetAiMetricsAsync(workspaceId, since, cancellationToken);
        if (metrics.EstimatedCostUsd < threshold) return;

        await notifications.NotifyAsync(new NotificationRequest(
            "ai.cost_alert",
            new Dictionary<string, object?>
            {
                ["cost"] = metrics.EstimatedCostUsd.ToString("0.0000"),
                ["threshold"] = threshold.ToString("0.00")
            },
            "/dashboard/gelyx-ai",
            "gelyx-ai.read"), cancellationToken);
        _lastAlertDate = today;
        _logger.LogWarning("Gelyx AI daily cost {Cost} exceeded the alert threshold {Threshold}", metrics.EstimatedCostUsd, threshold);
    }
}
