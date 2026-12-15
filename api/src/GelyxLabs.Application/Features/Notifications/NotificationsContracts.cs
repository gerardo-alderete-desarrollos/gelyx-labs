namespace GelyxLabs.Application.Features.Notifications;

using System.Text.Json;
using System.Threading.Channels;
using GelyxLabs.Application.Abstractions.Cqrs;
using GelyxLabs.Domain.Errors;

public sealed record NotificationDto(
    Guid Id,
    string Type,
    JsonElement? Data,
    string? Link,
    DateTimeOffset CreatedAt,
    bool IsRead);

public sealed record GetNotificationsQuery(int Limit = 50) : IQuery<IReadOnlyList<NotificationDto>>;
public sealed record MarkNotificationReadCommand(Guid Id) : ICommand<bool>;
public sealed record MarkAllNotificationsReadCommand : ICommand<int>;

public sealed record NotificationRequest(
    string Type,
    IReadOnlyDictionary<string, object?>? Data,
    string? Link,
    string? Permission);

public interface INotificationService
{
    Task NotifyAsync(NotificationRequest request, CancellationToken cancellationToken);
}

public sealed record NotificationSubscription(Guid Id, ChannelReader<NotificationDto> Reader);

public interface INotificationStream
{
    Task PublishAsync(NotificationDto notification, string? permission, CancellationToken cancellationToken);
    NotificationSubscription Subscribe(IReadOnlySet<string> permissions);
    void Unsubscribe(Guid subscriptionId);
}

public interface INotificationsRepository
{
    Task AddAsync(GelyxLabs.Domain.Entities.Notification notification, CancellationToken cancellationToken);
    Task<IReadOnlyList<NotificationDto>> GetForUserAsync(Guid userId, IReadOnlyCollection<string> permissions, int limit, CancellationToken cancellationToken);
    Task<bool> MarkReadAsync(Guid notificationId, Guid userId, IReadOnlyCollection<string> permissions, CancellationToken cancellationToken);
    Task<int> MarkAllReadAsync(Guid userId, IReadOnlyCollection<string> permissions, CancellationToken cancellationToken);
}

public static class NotificationsError
{
    public static readonly Error NotFound =
        new("notification_not_found", "The notification was not found.");
}
