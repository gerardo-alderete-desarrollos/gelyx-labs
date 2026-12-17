namespace GelyxLabs.Api.Services.GelyxAi;

using GelyxLabs.Application.Features.GelyxAi;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

/// <summary>
/// Data retention: every day archives conversations older than the retention period
/// (12 months by default) and blanks their messages and contact data.
/// </summary>
public sealed class ConversationRetentionService : BackgroundService
{
    private static readonly TimeSpan Interval = TimeSpan.FromHours(24);

    private readonly IServiceProvider _services;
    private readonly IConfiguration _configuration;
    private readonly ILogger<ConversationRetentionService> _logger;

    public ConversationRetentionService(IServiceProvider services, IConfiguration configuration, ILogger<ConversationRetentionService> logger)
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
                using var scope = _services.CreateScope();
                var repository = scope.ServiceProvider.GetRequiredService<IGelyxAiRepository>();
                var retentionDays = _configuration.GetValue("Ai:RetentionDays", 365);
                var purged = await repository.PurgeExpiredConversationsAsync(DateTimeOffset.UtcNow.AddDays(-retentionDays), stoppingToken);
                if (purged > 0) _logger.LogInformation("Gelyx AI retention: {Count} conversations archived", purged);
            }
            catch (Exception exception) when (exception is not OperationCanceledException)
            {
                _logger.LogError(exception, "Gelyx AI retention job failed");
            }
        }
        while (await timer.WaitForNextTickAsync(stoppingToken));
    }
}
