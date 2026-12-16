namespace GelyxLabs.Application.Features.Meetings;

using GelyxLabs.Application.Abstractions.Cqrs;
using GelyxLabs.Domain.Entities;
using GelyxLabs.Domain.Errors;

public sealed record CreateMeetingInvitationCommand(Guid LeadId, string MeetingTypeKey) : ICommand<MeetingInvitationDto>;
public sealed record GetPublicInvitationQuery(string Token) : IQuery<PublicInvitationDto>;
public sealed record BookMeetingCommand(string Token, string Name, string Email, string? Phone, DateTimeOffset StartsAt, bool Extend = false, bool PrivacyAccepted = false) : ICommand<BookedMeetingDto>;
public sealed record GetMeetingsQuery : IQuery<IReadOnlyList<MeetingDto>>;
public sealed record RescheduleMeetingCommand(Guid Id, DateTimeOffset StartsAt) : ICommand<MeetingDto>;
public sealed record GetMeetingAvailabilityQuery(Guid Id) : IQuery<IReadOnlyList<DaySlotsDto>>;
public sealed record CancelMeetingCommand(Guid Id) : ICommand<MeetingDto>;
public sealed record GetHolidaysQuery(int? Year = null) : IQuery<IReadOnlyList<HolidayDto>>;
public sealed record CreateHolidayCommand(DateOnly Date, string Name, bool IsBridge) : ICommand<HolidayDto>;
public sealed record DeleteHolidayCommand(Guid Id) : ICommand;
public sealed record GetAdvisorsQuery : IQuery<IReadOnlyList<AdvisorDto>>;
public sealed record CreateAdvisorCommand(string Name, string Email, string? CalendarId, string? UserEmail = null) : ICommand<AdvisorDto>;
public sealed record DeleteAdvisorCommand(Guid Id) : ICommand;
public sealed record GetMeetingTypesQuery : IQuery<IReadOnlyList<MeetingTypeDto>>;
public sealed record ExportMeetingsQuery : IQuery<string>;
public sealed record GetMeetingEligibilityQuery(Guid LeadId) : IQuery<IReadOnlyList<MeetingEligibilityDto>>;
public sealed record SendMeetingInvitationCommand(Guid LeadId, string MeetingTypeKey) : ICommand<MeetingInvitationDto>;

public sealed record MeetingEligibilityDto(string MeetingTypeKey, string Name, int DurationMinutes, bool IsEligible, string? Reason);
public sealed record GetPublicMeetingQuery(string Token) : IQuery<PublicMeetingDto>;
public sealed record CancelPublicMeetingCommand(string Token) : ICommand<PublicMeetingDto>;
public sealed record ReschedulePublicMeetingCommand(string Token, DateTimeOffset StartsAt) : ICommand<PublicMeetingDto>;

public sealed record PublicMeetingDto(
    string MeetingTypeName,
    DateTimeOffset StartsAt,
    int DurationMinutes,
    string Status,
    bool CanChange,
    DateTimeOffset? ChangeDeadline,
    string? MeetingLink,
    IReadOnlyList<DaySlotsDto> AvailableDays);

public sealed record MeetingInvitationDto(Guid Id, Guid LeadId, string MeetingTypeKey, string Token, string BookingUrl, DateTimeOffset? ExpiresAt, bool IsUsed);

public sealed record SlotDto(DateTimeOffset StartsAt, int AvailableAdvisors);

public sealed record DaySlotsDto(DateOnly Date, IReadOnlyList<SlotDto> Slots);

public sealed record PublicInvitationDto(
    string LeadName,
    string? LeadEmail,
    string? LeadPhone,
    string MeetingTypeKey,
    string MeetingTypeName,
    int DurationMinutes,
    int ExtensionMinutes,
    bool IsUsed,
    DateTimeOffset? ExpiresAt,
    IReadOnlyList<DaySlotsDto> Days);

public sealed record BookedMeetingDto(Guid Id, DateTimeOffset StartsAt, int DurationMinutes, string MeetingTypeName, string Status);

public sealed record MeetingDto(
    Guid Id,
    Guid? LeadId,
    string MeetingTypeKey,
    Guid? AdvisorId,
    DateTimeOffset StartsAt,
    int DurationMinutes,
    string Status,
    string AttendeeName,
    string AttendeeEmail,
    string? AttendeePhone,
    DateTimeOffset CreatedAt);

public sealed record HolidayDto(Guid Id, DateOnly Date, string Name, bool IsBridge);

public sealed record AdvisorDto(Guid Id, string Name, string Email, string? CalendarId, bool IsActive, Guid? UserId = null, string? UserEmail = null);

public sealed record MeetingTypeDto(string Key, string Name, int DurationMinutes, int ExtensionMinutes, bool RequiresSupportPlan);

public interface IMeetingsRepository
{
    Task<Lead?> FindLeadAsync(Guid id, CancellationToken cancellationToken);
    Task<MeetingType?> FindMeetingTypeAsync(string key, CancellationToken cancellationToken);
    Task<IReadOnlyList<MeetingType>> GetMeetingTypesAsync(CancellationToken cancellationToken);
    Task AddInvitationAsync(MeetingInvitation invitation, CancellationToken cancellationToken);
    Task<MeetingInvitation?> FindInvitationByTokenAsync(string token, CancellationToken cancellationToken);
    Task<MeetingInvitation?> FindOpenInvitationAsync(Guid leadId, string meetingTypeKey, DateTimeOffset now, CancellationToken cancellationToken);
    Task<IReadOnlyList<Meeting>> GetMeetingsByLeadAsync(Guid leadId, CancellationToken cancellationToken);
    Task<ClientProject?> FindProjectByLeadAsync(Guid leadId, CancellationToken cancellationToken);
    Task<IReadOnlyList<Holiday>> GetHolidaysAsync(int? year, CancellationToken cancellationToken);
    Task<Holiday?> FindHolidayAsync(Guid id, CancellationToken cancellationToken);
    Task AddHolidayAsync(Holiday holiday, CancellationToken cancellationToken);
    Task DeleteHolidayAsync(Holiday holiday, CancellationToken cancellationToken);
    Task<IReadOnlyList<Advisor>> GetAdvisorsAsync(bool onlyActive, CancellationToken cancellationToken);
    Task<Advisor?> FindAdvisorAsync(Guid id, CancellationToken cancellationToken);
    Task<Advisor?> FindAdvisorByUserIdAsync(Guid userId, CancellationToken cancellationToken);
    Task<IReadOnlyList<AdvisorDto>> GetAdvisorDtosAsync(CancellationToken cancellationToken);
    Task<AppUser?> FindUserByEmailAsync(string email, CancellationToken cancellationToken);
    Task AddAdvisorAsync(Advisor advisor, CancellationToken cancellationToken);
    Task DeleteAdvisorAsync(Advisor advisor, CancellationToken cancellationToken);
    Task<IReadOnlyList<Meeting>> GetMeetingsInRangeAsync(DateTimeOffset from, DateTimeOffset to, CancellationToken cancellationToken);
    Task<IReadOnlyList<Meeting>> GetMeetingsStartingBeforeAsync(DateTimeOffset before, CancellationToken cancellationToken);
    Task<IReadOnlyList<Meeting>> GetMeetingsAsync(Guid? advisorId, CancellationToken cancellationToken);
    IAsyncEnumerable<Meeting> ExportMeetingsAsync(Guid? advisorId, CancellationToken cancellationToken);
    Task<Meeting?> FindMeetingAsync(Guid id, CancellationToken cancellationToken);
    Task AddMeetingAsync(Meeting meeting, CancellationToken cancellationToken);
    Task<Meeting?> FindMeetingByAttendeeTokenAsync(string token, CancellationToken cancellationToken);
    Task<Meeting?> FindMeetingByGoogleEventIdAsync(string eventId, CancellationToken cancellationToken);
    Task<IReadOnlyList<string>> GetCalendarIdsInUseAsync(CancellationToken cancellationToken);
    Task<CalendarSyncState?> FindCalendarSyncStateAsync(string calendarId, CancellationToken cancellationToken);
    Task SaveCalendarSyncStateAsync(string calendarId, string? syncToken, CancellationToken cancellationToken);
    Task AddRemindersAsync(IEnumerable<MeetingReminder> reminders, CancellationToken cancellationToken);
    Task<IReadOnlyList<MeetingReminder>> GetRemindersAsync(Guid meetingId, CancellationToken cancellationToken);
    Task<IReadOnlyList<MeetingReminder>> GetDueRemindersAsync(DateTimeOffset now, CancellationToken cancellationToken);
    Task DeleteRemindersAsync(IEnumerable<MeetingReminder> reminders, CancellationToken cancellationToken);
    Task AddLeadActivityAsync(LeadActivity activity, CancellationToken cancellationToken);
    Task<int> DeleteExpiredInvitationsAsync(DateTimeOffset expiredBefore, CancellationToken cancellationToken);
    Task<int> DeleteClosedMeetingsAsync(DateTimeOffset before, CancellationToken cancellationToken);
    /// <summary>
    /// Runs the action inside a transaction guarded by a Postgres advisory lock
    /// (serializes bookings to avoid double-booking). Uses the provider execution
    /// strategy so retrying connections stay supported.
    /// </summary>
    Task<T> ExecuteWithBookingLockAsync<T>(Func<Task<T>> action, CancellationToken cancellationToken);
    Task SaveChangesAsync(CancellationToken cancellationToken);
}

public static class MeetingsError
{
    public static readonly Error InvitationNotFound = new("meeting_invitation_not_found", "The meeting invitation was not found.");
    public static readonly Error InvitationUsed = new("meeting_invitation_used", "This invitation was already used.");
    public static readonly Error InvitationExpired = new("meeting_invitation_expired", "This invitation has expired.");
    public static readonly Error SlotUnavailable = new("meeting_slot_unavailable", "The selected slot is no longer available.");
    public static readonly Error InvalidSlot = new("meeting_invalid_slot", "The selected slot is not offered.");
    public static readonly Error MeetingTypeNotFound = new("meeting_type_not_found", "The meeting type was not found.");
    public static readonly Error SupportPlanRequired = new("support_plan_required", "This meeting type requires a Negocio or Premium support plan.");
    public static readonly Error MeetingNotFound = new("meeting_not_found", "The meeting was not found.");
    public static readonly Error LeadNotFound = new("lead_not_found", "Lead was not found.");
    public static readonly Error HolidayNotFound = new("holiday_not_found", "Holiday was not found.");
    public static readonly Error HolidayDuplicate = new("holiday_duplicate", "There is already a holiday on that date.");
    public static readonly Error AdvisorNotFound = new("advisor_not_found", "Advisor was not found.");
    public static readonly Error AdvisorUserNotFound = new("advisor_user_not_found", "The linked user was not found.");
    public static readonly Error AdvisorUserAlreadyLinked = new("advisor_user_already_linked", "This user is already linked to another advisor.");
    public static readonly Error ChangeTooLate = new("meeting_change_too_late", "Meetings can only be changed up to 1 hour before the start time.");
    public static readonly Error MeetingCancelled = new("meeting_cancelled", "This meeting was cancelled.");
    public static readonly Error MeetingTypeNotAllowed = new("meeting_type_not_allowed", "This meeting type cannot be scheduled for the lead in its current state.");
}
