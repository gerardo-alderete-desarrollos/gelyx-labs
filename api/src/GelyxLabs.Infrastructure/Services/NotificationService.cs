namespace GelyxLabs.Infrastructure.Services;

using System.Text.Json;
using GelyxLabs.Application.Features.Notifications;
using GelyxLabs.Domain.Entities;

public sealed class NotificationService(INotificationsRepository repository, INotificationStream stream) : INotificationService
{
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);

    public async Task NotifyAsync(NotificationRequest request, CancellationToken cancellationToken)
    {
        var notification = new Notification
        {
            Type = request.Type,
            DataJson = request.Data is null ? null : JsonSerializer.Serialize(request.Data, JsonOptions),
            Link = request.Link,
            Permission = request.Permission
        };

        await repository.AddAsync(notification, cancellationToken);
        await stream.PublishAsync(ToDto(notification), request.Permission, cancellationToken);
    }

    private static NotificationDto ToDto(Notification notification) => new(
        notification.Id,
        notification.Type,
        string.IsNullOrWhiteSpace(notification.DataJson)
            ? null
            : JsonSerializer.Deserialize<JsonElement>(notification.DataJson, JsonOptions),
        notification.Link,
        notification.CreatedAt,
        false);
}
