namespace GelyxLabs.Application.Features.Meetings;

using GelyxLabs.Application.Abstractions.Security;

public sealed record MeetingScope(Guid? AdvisorId, bool CanReadAll);

/// <summary>
/// Data scoping for advisor users: a user linked to an advisor only sees that
/// advisor's meetings unless their role grants meetings.read-all.
/// </summary>
public static class MeetingAccess
{
    public const string ReadAllPermission = "meetings.read-all";

    public static bool CanReadAll(IReadOnlyCollection<string> permissions) =>
        permissions.Contains(ReadAllPermission, StringComparer.Ordinal);

    public static Guid? ScopeAdvisorId(Guid? linkedAdvisorId, bool canReadAll) =>
        canReadAll ? null : linkedAdvisorId;

    public static bool CanAccess(Guid? meetingAdvisorId, Guid? linkedAdvisorId, bool canReadAll) =>
        canReadAll || linkedAdvisorId is null || meetingAdvisorId == linkedAdvisorId;

    public static async Task<MeetingScope> ResolveAsync(
        IMeetingsRepository repository,
        ICurrentUserService currentUser,
        IPermissionService permissionService,
        CancellationToken cancellationToken)
    {
        if (currentUser.UserId is not { } userId) return new MeetingScope(null, true);

        var advisor = await repository.FindAdvisorByUserIdAsync(userId, cancellationToken);
        if (advisor is null) return new MeetingScope(null, true);

        var permissions = await permissionService.GetPermissionsAsync(userId, cancellationToken);
        var canReadAll = CanReadAll(permissions);
        return new MeetingScope(ScopeAdvisorId(advisor.Id, canReadAll), canReadAll);
    }

    public static async Task<bool> CanAccessMeetingAsync(
        IMeetingsRepository repository,
        Guid? meetingAdvisorId,
        ICurrentUserService currentUser,
        IPermissionService permissionService,
        CancellationToken cancellationToken)
    {
        var scope = await ResolveAsync(repository, currentUser, permissionService, cancellationToken);
        return CanAccess(meetingAdvisorId, scope.AdvisorId, scope.CanReadAll);
    }
}
