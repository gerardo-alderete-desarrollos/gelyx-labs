namespace GelyxLabs.Api.Services.Meetings;

using GelyxLabs.Application.Features.Meetings;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

/// <summary>
/// Polls Google Calendar for external changes (moves, cancellations) and
/// reconciles them into the meetings table. Google has no free push channel
/// without a public HTTPS webhook, so incremental polling with a sync token is
/// the lower-footprint option. Interval is configured with
/// Calendar:SyncIntervalMinutes (0 disables it).
/// </summary>
public sealed class CalendarSyncBackgroundService : BackgroundService
{
    private readonly IServiceScopeFactory _scopeFactory;
    private readonly IConfiguration _configuration;
    private readonly ILogger<CalendarSyncBackgroundService> _logger;

    public CalendarSyncBackgroundService(
        IServiceScopeFactory scopeFactory,
        IConfiguration configuration,
        ILogger<CalendarSyncBackgroundService> logger)
    {
        _scopeFactory = scopeFactory;
        _configuration = configuration;
        _logger = logger;
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        var intervalMinutes = _configuration.GetValue("Calendar:SyncIntervalMinutes", 5);
        if (intervalMinutes <= 0) return;

        var interval = TimeSpan.FromMinutes(intervalMinutes);
        while (!stoppingToken.IsCancellationRequested)
        {
            try
            {
                using var scope = _scopeFactory.CreateScope();
                var synchronizer = scope.ServiceProvider.GetRequiredService<ICalendarSynchronizer>();
                var applied = await synchronizer.SyncAsync(stoppingToken);
                if (applied > 0) _logger.LogInformation("Applied {Count} Google Calendar changes to meetings", applied);
            }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
            {
                break;
            }
            catch (Exception ex)
            {
                _logger.LogWarning(ex, "Google Calendar synchronization failed.");
            }

            try
            {
                await Task.Delay(interval, stoppingToken);
            }
            catch (TaskCanceledException)
            {
                break;
            }
        }
    }
}
