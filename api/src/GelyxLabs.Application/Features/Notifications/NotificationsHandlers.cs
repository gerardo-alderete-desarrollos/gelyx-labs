namespace GelyxLabs.Application.Features.Notifications;

using GelyxLabs.Application.Abstractions.Cqrs;
using GelyxLabs.Application.Abstractions.Security;
using GelyxLabs.Domain.Common;

public sealed class GetNotificationsHandler(
    INotificationsRepository repository,
    ICurrentUserService currentUser,
    IPermissionService permissionService)
    : IQueryHandler<GetNotificationsQuery, IReadOnlyList<NotificationDto>>
{
    public async Task<Result<IReadOnlyList<NotificationDto>>> Handle(GetNotificationsQuery query, CancellationToken cancellationToken)
    {
        if (currentUser.UserId is not { } userId) return Result.Success<IReadOnlyList<NotificationDto>>([]);

        var permissions = await permissionService.GetPermissionsAsync(userId, cancellationToken);
        var limit = Math.Clamp(query.Limit, 1, 100);
        return Result.Success(await repository.GetForUserAsync(userId, permissions, limit, cancellationToken));
    }
}

public sealed class MarkNotificationReadHandler(
    INotificationsRepository repository,
    ICurrentUserService currentUser,
    IPermissionService permissionService)
    : ICommandHandler<MarkNotificationReadCommand, bool>
{
    public async Task<Result<bool>> Handle(MarkNotificationReadCommand command, CancellationToken cancellationToken)
    {
        if (currentUser.UserId is not { } userId)
            return Result.Failure<bool>(NotificationsError.NotFound);

        var permissions = await permissionService.GetPermissionsAsync(userId, cancellationToken);
        return await repository.MarkReadAsync(command.Id, userId, permissions, cancellationToken)
            ? Result.Success(true)
            : Result.Failure<bool>(NotificationsError.NotFound);
    }
}

public sealed class MarkAllNotificationsReadHandler(
    INotificationsRepository repository,
    ICurrentUserService currentUser,
    IPermissionService permissionService)
    : ICommandHandler<MarkAllNotificationsReadCommand, int>
{
    public async Task<Result<int>> Handle(MarkAllNotificationsReadCommand command, CancellationToken cancellationToken)
    {
        if (currentUser.UserId is not { } userId) return Result.Success(0);

        var permissions = await permissionService.GetPermissionsAsync(userId, cancellationToken);
        return Result.Success(await repository.MarkAllReadAsync(userId, permissions, cancellationToken));
    }
}
