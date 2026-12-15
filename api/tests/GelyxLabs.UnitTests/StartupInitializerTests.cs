using GelyxLabs.Application.Abstractions.Security;
using GelyxLabs.Infrastructure.Services;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using NSubstitute;
using Xunit;

namespace GelyxLabs.UnitTests;

public sealed class StartupInitializerTests
{
    [Fact]
    public async Task StartAsync_RetriesModuleSyncAfterAConcurrencyConflict()
    {
        var synchronizer = new FlakyModuleSynchronizer(failures: 1);
        using var provider = BuildProvider(synchronizer);
        var initializer = new StartupInitializer(provider, NullLogger<StartupInitializer>.Instance);

        await initializer.StartAsync(CancellationToken.None);

        Assert.Equal(2, synchronizer.Attempts);
    }

    [Fact]
    public async Task StartAsync_GivesUpAfterTheRetryLimit()
    {
        var synchronizer = new FlakyModuleSynchronizer(failures: 10);
        using var provider = BuildProvider(synchronizer);
        var initializer = new StartupInitializer(provider, NullLogger<StartupInitializer>.Instance);

        await initializer.StartAsync(CancellationToken.None);

        Assert.Equal(3, synchronizer.Attempts);
    }

    private static ServiceProvider BuildProvider(IModuleSynchronizer synchronizer)
    {
        var services = new ServiceCollection();
        services.AddScoped(_ => Substitute.For<IDatabaseInitializer>());
        services.AddSingleton(synchronizer);
        return services.BuildServiceProvider();
    }

    private sealed class FlakyModuleSynchronizer(int failures) : IModuleSynchronizer
    {
        public int Attempts { get; private set; }

        public Task SynchronizeAsync(CancellationToken cancellationToken = default)
        {
            Attempts++;
            return Attempts <= failures
                ? Task.FromException(new DbUpdateConcurrencyException("concurrency conflict"))
                : Task.CompletedTask;
        }
    }
}
