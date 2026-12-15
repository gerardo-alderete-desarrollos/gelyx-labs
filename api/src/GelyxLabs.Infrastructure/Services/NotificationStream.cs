namespace GelyxLabs.Infrastructure.Services;

using System.Collections.Concurrent;
using System.Threading.Channels;
using GelyxLabs.Application.Features.Notifications;

/// <summary>
/// In-process fan-out for the SSE stream. A notification is delivered only to
/// subscribers whose permission set matches its audience. Multi-instance
/// deployments would need a shared bus (e.g. Postgres LISTEN/NOTIFY).
/// </summary>
public sealed class NotificationStream : INotificationStream
{
    private sealed record Subscription(IReadOnlySet<string> Permissions, Channel<NotificationDto> Channel);

    private readonly ConcurrentDictionary<Guid, Subscription> _subscriptions = new();

    public Task PublishAsync(NotificationDto notification, string? permission, CancellationToken cancellationToken)
    {
        foreach (var subscription in _subscriptions.Values)
        {
            if (permission is null || subscription.Permissions.Contains(permission))
            {
                subscription.Channel.Writer.TryWrite(notification);
            }
        }

        return Task.CompletedTask;
    }

    public NotificationSubscription Subscribe(IReadOnlySet<string> permissions)
    {
        var id = Guid.NewGuid();
        var channel = Channel.CreateBounded<NotificationDto>(new BoundedChannelOptions(100)
        {
            FullMode = BoundedChannelFullMode.DropOldest,
            SingleReader = true
        });
        _subscriptions[id] = new Subscription(permissions, channel);
        return new NotificationSubscription(id, channel.Reader);
    }

    public void Unsubscribe(Guid subscriptionId)
    {
        if (_subscriptions.TryRemove(subscriptionId, out var subscription))
        {
            subscription.Channel.Writer.TryComplete();
        }
    }
}
