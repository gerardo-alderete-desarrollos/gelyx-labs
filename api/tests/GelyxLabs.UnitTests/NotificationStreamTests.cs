using GelyxLabs.Application.Features.Notifications;
using GelyxLabs.Infrastructure.Services;
using Xunit;

namespace GelyxLabs.UnitTests;

public sealed class NotificationStreamTests
{
    private static NotificationDto Notification() =>
        new(Guid.NewGuid(), "lead.created", null, "/dashboard/leads", DateTimeOffset.UtcNow, false);

    [Fact]
    public async Task Publish_DeliversOnlyToSubscribersWithTheAudiencePermission()
    {
        var stream = new NotificationStream();
        var leadsSubscriber = stream.Subscribe(new HashSet<string>(["leads.read"]));
        var meetingsSubscriber = stream.Subscribe(new HashSet<string>(["meetings.read"]));

        var notification = Notification();
        await stream.PublishAsync(notification, "leads.read", CancellationToken.None);

        Assert.True(leadsSubscriber.Reader.TryRead(out var delivered));
        Assert.Equal(notification.Id, delivered!.Id);
        Assert.False(meetingsSubscriber.Reader.TryRead(out _));
    }

    [Fact]
    public async Task Publish_ReachesEveryoneWhenThereIsNoAudiencePermission()
    {
        var stream = new NotificationStream();
        var subscriber = stream.Subscribe(new HashSet<string>());

        await stream.PublishAsync(Notification(), null, CancellationToken.None);

        Assert.True(subscriber.Reader.TryRead(out _));
    }

    [Fact]
    public void Unsubscribe_CompletesTheReader()
    {
        var stream = new NotificationStream();
        var subscription = stream.Subscribe(new HashSet<string>());

        stream.Unsubscribe(subscription.Id);

        Assert.False(subscription.Reader.TryRead(out _));
    }
}
