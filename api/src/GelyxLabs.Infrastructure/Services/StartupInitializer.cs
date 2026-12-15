using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.EntityFrameworkCore;
using System.Threading.Tasks;

namespace GelyxLabs.Infrastructure.Services;

public class StartupInitializer : IHostedService
{
    private const int ModuleSyncMaxAttempts = 3;
    private readonly IServiceProvider _serviceProvider;
    private readonly ILogger<StartupInitializer> _logger;
    private readonly TaskCompletionSource _completionSource = new();

    public StartupInitializer(IServiceProvider serviceProvider, ILogger<StartupInitializer> logger)
    {
        _serviceProvider = serviceProvider;
        _logger = logger;
    }

    public Task Completion => _completionSource.Task;

    public async Task StartAsync(CancellationToken cancellationToken)
    {
        _logger.LogInformation("Starting application initialization...");

        // A dedicated scope for the seed keeps its tracked entities (e.g. users with
        // an xmin concurrency token) out of the module synchronization context.
        using (var scope = _serviceProvider.CreateScope())
        {
            var databaseInitializer = scope.ServiceProvider.GetRequiredService<IDatabaseInitializer>();
            await databaseInitializer.InitializeAsync(cancellationToken);
        }

        await SynchronizeModulesAsync(cancellationToken);

        _logger.LogInformation("Application initialization completed");
        _completionSource.SetResult();
    }

    /// <summary>
    /// Retries the module sync in a fresh scope: during a rolling deploy two
    /// instances can race on the same rows and one gets a concurrency conflict.
    /// </summary>
    private async Task SynchronizeModulesAsync(CancellationToken cancellationToken)
    {
        for (var attempt = 1; attempt <= ModuleSyncMaxAttempts; attempt++)
        {
            using var scope = _serviceProvider.CreateScope();
            var moduleSynchronizer = scope.ServiceProvider.GetRequiredService<IModuleSynchronizer>();
            try
            {
                await moduleSynchronizer.SynchronizeAsync(cancellationToken);
                _logger.LogInformation("Module synchronization completed");
                return;
            }
            catch (DbUpdateConcurrencyException ex) when (attempt < ModuleSyncMaxAttempts)
            {
                var entries = string.Join("; ", ex.Entries.Select(entry =>
                {
                    var key = entry.Metadata.FindPrimaryKey()?.Properties
                        .Select(property => $"{property.Name}={entry.Property(property.Name).CurrentValue}") ?? [];
                    var modified = entry.Properties.Where(property => property.IsModified)
                        .Select(property => $"{property.Metadata.Name}:'{property.OriginalValue}'->'{property.CurrentValue}'");
                    return $"{entry.Metadata.ClrType.Name}({string.Join(",", key)}) [{string.Join(", ", modified)}]";
                }));
                _logger.LogWarning(ex,
                    "Module synchronization hit a concurrency conflict (attempt {Attempt} of {MaxAttempts}) on {Entries}; retrying with a fresh scope.",
                    attempt, ModuleSyncMaxAttempts, entries);
            }
            catch (Exception ex) when (ex is not OperationCanceledException)
            {
                _logger.LogWarning(ex, "Module synchronization failed; schema may not exist. Will retry on next run if MIGRATE_ON_STARTUP is enabled.");
                return;
            }

            await Task.Delay(TimeSpan.FromMilliseconds(500 * attempt), cancellationToken);
        }
    }

    public Task StopAsync(CancellationToken cancellationToken)
    {
        return Task.CompletedTask;
    }
}
