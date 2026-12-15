namespace GelyxLabs.Infrastructure.Services;

using System.Text.Json;
using GelyxLabs.Application.Features.Notifications;
using GelyxLabs.Domain.Entities;
using GelyxLabs.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

public sealed class NotificationsRepository(AppDbContext context) : INotificationsRepository
{
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);

    public async Task AddAsync(Notification notification, CancellationToken cancellationToken)
    {
        context.Notifications.Add(notification);
        await context.SaveChangesAsync(cancellationToken);
    }

    public async Task<IReadOnlyList<NotificationDto>> GetForUserAsync(
        Guid userId,
        IReadOnlyCollection<string> permissions,
        int limit,
        CancellationToken cancellationToken)
    {
        var allowed = permissions.ToArray();
        var rows = await context.Notifications.AsNoTracking()
            .Where(notification => notification.Permission == null || allowed.Contains(notification.Permission))
            .OrderByDescending(notification => notification.CreatedAt)
            .Take(limit)
            .Select(notification => new
            {
                notification.Id,
                notification.Type,
                notification.DataJson,
                notification.Link,
                notification.CreatedAt,
                IsRead = context.NotificationReads.Any(read => read.NotificationId == notification.Id && read.UserId == userId)
            })
            .ToArrayAsync(cancellationToken);

        return rows
            .Select(row => new NotificationDto(row.Id, row.Type, ToData(row.DataJson), row.Link, row.CreatedAt, row.IsRead))
            .ToArray();
    }

    public async Task<bool> MarkReadAsync(
        Guid notificationId,
        Guid userId,
        IReadOnlyCollection<string> permissions,
        CancellationToken cancellationToken)
    {
        var notification = await context.Notifications.AsNoTracking()
            .SingleOrDefaultAsync(candidate => candidate.Id == notificationId, cancellationToken);
        if (notification is null || (notification.Permission is not null && !permissions.Contains(notification.Permission)))
            return false;

        var alreadyRead = await context.NotificationReads
            .AnyAsync(read => read.NotificationId == notificationId && read.UserId == userId, cancellationToken);
        if (!alreadyRead)
        {
            context.NotificationReads.Add(new NotificationRead { NotificationId = notificationId, UserId = userId });
            await context.SaveChangesAsync(cancellationToken);
        }

        return true;
    }

    public async Task<int> MarkAllReadAsync(
        Guid userId,
        IReadOnlyCollection<string> permissions,
        CancellationToken cancellationToken)
    {
        var allowed = permissions.ToArray();
        var unread = await context.Notifications
            .Where(notification => notification.Permission == null || allowed.Contains(notification.Permission))
            .Where(notification => !context.NotificationReads.Any(read => read.NotificationId == notification.Id && read.UserId == userId))
            .Select(notification => notification.Id)
            .ToArrayAsync(cancellationToken);

        if (unread.Length == 0) return 0;

        context.NotificationReads.AddRange(unread.Select(id => new NotificationRead { NotificationId = id, UserId = userId }));
        await context.SaveChangesAsync(cancellationToken);
        return unread.Length;
    }

    private static JsonElement? ToData(string? dataJson) =>
        string.IsNullOrWhiteSpace(dataJson) ? null : JsonSerializer.Deserialize<JsonElement>(dataJson, JsonOptions);
}
