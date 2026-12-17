namespace GelyxLabs.Api.Services.GelyxAi;

using GelyxLabs.Application.Abstractions.Dispatching;
using GelyxLabs.Application.Features.GelyxAi;
using GelyxLabs.Domain.Entities;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

/// <summary>
/// Drains the persisted outbox (WhatsApp inbound/outbound) in the background.
/// The webhook only enqueues work; AI is never called inside the webhook request.
/// </summary>
public sealed class OutboxProcessorService : BackgroundService
{
    private const int BatchSize = 10;
    private const int MaxAttempts = 3;
    private static readonly TimeSpan Interval = TimeSpan.FromSeconds(5);

    private readonly IServiceProvider _services;
    private readonly ILogger<OutboxProcessorService> _logger;

    public OutboxProcessorService(IServiceProvider services, ILogger<OutboxProcessorService> logger)
    {
        _services = services;
        _logger = logger;
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        using var timer = new PeriodicTimer(Interval);
        do
        {
            try
            {
                await ProcessBatchAsync(stoppingToken);
            }
            catch (Exception exception) when (exception is not OperationCanceledException)
            {
                _logger.LogError(exception, "Gelyx AI outbox batch failed");
            }
        }
        while (await timer.WaitForNextTickAsync(stoppingToken));
    }

    private async Task ProcessBatchAsync(CancellationToken cancellationToken)
    {
        using var scope = _services.CreateScope();
        var repository = scope.ServiceProvider.GetRequiredService<IGelyxAiRepository>();
        var dispatcher = scope.ServiceProvider.GetRequiredService<IDispatcher>();
        var messages = await repository.ClaimOutboxAsync(BatchSize, cancellationToken);
        foreach (var message in messages)
        {
            try
            {
                switch (message.Type)
                {
                    case OutboxTypes.WhatsAppInbound:
                    {
                        var result = await dispatcher.Send(new ProcessWhatsAppInboundCommand(message.Id), cancellationToken);
                        await SaveResultAsync(repository, message, result.IsSuccess, result.IsSuccess ? null : result.Error.Code, null, cancellationToken);
                        break;
                    }
                    case OutboxTypes.WhatsAppOutbound:
                    {
                        var result = await dispatcher.Send(new SendWhatsAppOutboundCommand(message.Id), cancellationToken);
                        await SaveResultAsync(repository, message, result.IsSuccess, result.IsSuccess ? null : result.Error.Code,
                            result.IsSuccess ? result.Value : null, cancellationToken);
                        break;
                    }
                    default:
                        await repository.SaveOutboxResultAsync(message.Id, "failed", "unknown_outbox_type", null, null, cancellationToken);
                        break;
                }
            }
            catch (Exception exception) when (exception is not OperationCanceledException)
            {
                _logger.LogError(exception, "Gelyx AI outbox message {MessageId} failed", message.Id);
                await SaveResultAsync(repository, message, success: false, "unexpected_error", null, cancellationToken);
            }
        }
    }

    private static async Task SaveResultAsync(IGelyxAiRepository repository, OutboxMessage message, bool success, string? error, string? externalId, CancellationToken cancellationToken)
    {
        if (success)
        {
            await repository.SaveOutboxResultAsync(message.Id, "done", null, externalId, null, cancellationToken);
            return;
        }
        var retry = message.Attempts < MaxAttempts;
        await repository.SaveOutboxResultAsync(
            message.Id,
            retry ? "pending" : "failed",
            error,
            null,
            retry ? DateTimeOffset.UtcNow.AddSeconds(30 * message.Attempts) : null,
            cancellationToken);
    }
}
