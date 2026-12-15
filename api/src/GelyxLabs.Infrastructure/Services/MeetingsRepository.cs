namespace GelyxLabs.Infrastructure.Services;

using GelyxLabs.Application.Features.Meetings;
using GelyxLabs.Domain.Entities;
using GelyxLabs.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

public sealed class MeetingsRepository : IMeetingsRepository
{
    private readonly AppDbContext _context;

    public MeetingsRepository(AppDbContext context) => _context = context;

    public Task<Lead?> FindLeadAsync(Guid id, CancellationToken cancellationToken) =>
        _context.Leads.SingleOrDefaultAsync(l => l.Id == id, cancellationToken);

    public Task<MeetingType?> FindMeetingTypeAsync(string key, CancellationToken cancellationToken) =>
        _context.MeetingTypes.SingleOrDefaultAsync(t => t.Key == key, cancellationToken);

    public async Task<IReadOnlyList<MeetingType>> GetMeetingTypesAsync(CancellationToken cancellationToken) =>
        await _context.MeetingTypes.AsNoTracking().Where(t => t.IsActive).OrderBy(t => t.SortOrder).ToListAsync(cancellationToken);

    public async Task AddInvitationAsync(MeetingInvitation invitation, CancellationToken cancellationToken) =>
        await _context.MeetingInvitations.AddAsync(invitation, cancellationToken);

    public Task<MeetingInvitation?> FindInvitationByTokenAsync(string token, CancellationToken cancellationToken) =>
        _context.MeetingInvitations.SingleOrDefaultAsync(i => i.Token == token, cancellationToken);

    public async Task<IReadOnlyList<Meeting>> GetMeetingsByLeadAsync(Guid leadId, CancellationToken cancellationToken) =>
        await _context.Meetings.AsNoTracking().Where(m => m.LeadId == leadId).OrderByDescending(m => m.StartsAt).ToListAsync(cancellationToken);

    public Task<ClientProject?> FindProjectByLeadAsync(Guid leadId, CancellationToken cancellationToken) =>
        _context.ClientProjects.AsNoTracking().OrderByDescending(p => p.CreatedAt).FirstOrDefaultAsync(p => p.LeadId == leadId, cancellationToken);

    public Task<MeetingInvitation?> FindOpenInvitationAsync(Guid leadId, string meetingTypeKey, DateTimeOffset now, CancellationToken cancellationToken) =>
        _context.MeetingInvitations.AsNoTracking()
            .Where(i => i.LeadId == leadId && i.MeetingTypeKey == meetingTypeKey && !i.IsUsed && (i.ExpiresAt == null || i.ExpiresAt > now))
            .OrderByDescending(i => i.CreatedAt)
            .FirstOrDefaultAsync(cancellationToken);

    public async Task<IReadOnlyList<Holiday>> GetHolidaysAsync(int? year, CancellationToken cancellationToken)
    {
        var query = _context.Holidays.AsNoTracking();
        if (year is not null)
        {
            var start = new DateOnly(year.Value, 1, 1);
            var end = new DateOnly(year.Value, 12, 31);
            query = query.Where(h => h.Date >= start && h.Date <= end);
        }
        return await query.OrderBy(h => h.Date).ToListAsync(cancellationToken);
    }

    public Task<Holiday?> FindHolidayAsync(Guid id, CancellationToken cancellationToken) =>
        _context.Holidays.SingleOrDefaultAsync(h => h.Id == id, cancellationToken);

    public async Task AddHolidayAsync(Holiday holiday, CancellationToken cancellationToken) =>
        await _context.Holidays.AddAsync(holiday, cancellationToken);

    public Task DeleteHolidayAsync(Holiday holiday, CancellationToken cancellationToken)
    {
        _context.Holidays.Remove(holiday);
        return Task.CompletedTask;
    }

    public async Task<IReadOnlyList<Advisor>> GetAdvisorsAsync(bool onlyActive, CancellationToken cancellationToken)
    {
        var query = _context.Advisors.AsNoTracking();
        if (onlyActive) query = query.Where(a => a.IsActive);
        return await query.OrderBy(a => a.SortOrder).ToListAsync(cancellationToken);
    }

    public Task<Advisor?> FindAdvisorAsync(Guid id, CancellationToken cancellationToken) =>
        _context.Advisors.SingleOrDefaultAsync(a => a.Id == id, cancellationToken);

    public Task<Advisor?> FindAdvisorByUserIdAsync(Guid userId, CancellationToken cancellationToken) =>
        _context.Advisors.SingleOrDefaultAsync(a => a.UserId == userId, cancellationToken);

    public async Task<IReadOnlyList<AdvisorDto>> GetAdvisorDtosAsync(CancellationToken cancellationToken) =>
        await (from advisor in _context.Advisors.AsNoTracking()
               join user in _context.Users on advisor.UserId equals user.Id into users
               from user in users.DefaultIfEmpty()
               orderby advisor.SortOrder, advisor.Name
               select new AdvisorDto(advisor.Id, advisor.Name, advisor.Email, advisor.CalendarId, advisor.IsActive,
                   advisor.UserId, user != null ? user.Email : null))
            .ToArrayAsync(cancellationToken);

    public Task<AppUser?> FindUserByEmailAsync(string email, CancellationToken cancellationToken) =>
        _context.Users.SingleOrDefaultAsync(u => u.NormalizedEmail == email.ToUpper() && !u.IsDeleted, cancellationToken);

    public async Task AddAdvisorAsync(Advisor advisor, CancellationToken cancellationToken) =>
        await _context.Advisors.AddAsync(advisor, cancellationToken);

    public Task DeleteAdvisorAsync(Advisor advisor, CancellationToken cancellationToken)
    {
        _context.Advisors.Remove(advisor);
        return Task.CompletedTask;
    }

    public async Task<IReadOnlyList<Meeting>> GetMeetingsInRangeAsync(DateTimeOffset from, DateTimeOffset to, CancellationToken cancellationToken) =>
        await _context.Meetings.AsNoTracking()
            .Where(m => m.StartsAt >= from && m.StartsAt <= to)
            .OrderBy(m => m.StartsAt)
            .ToListAsync(cancellationToken);

    public async Task<IReadOnlyList<Meeting>> GetMeetingsStartingBeforeAsync(DateTimeOffset before, CancellationToken cancellationToken) =>
        await _context.Meetings
            .Where(m => m.Status == "confirmed" && m.StartsAt < before)
            .OrderBy(m => m.StartsAt)
            .Take(100)
            .ToListAsync(cancellationToken);

    public async Task<IReadOnlyList<Meeting>> GetMeetingsAsync(Guid? advisorId, CancellationToken cancellationToken) =>
        await _context.Meetings.AsNoTracking()
            .Where(m => advisorId == null || m.AdvisorId == advisorId)
            .OrderByDescending(m => m.StartsAt)
            .Take(200)
            .ToListAsync(cancellationToken);

    public async IAsyncEnumerable<Meeting> ExportMeetingsAsync(Guid? advisorId, [System.Runtime.CompilerServices.EnumeratorCancellation] CancellationToken cancellationToken)
    {
        var query = _context.Meetings.AsNoTracking()
            .Where(m => advisorId == null || m.AdvisorId == advisorId)
            .OrderByDescending(m => m.StartsAt).Take(10_000).AsAsyncEnumerable();
        await foreach (var meeting in query.WithCancellation(cancellationToken))
        {
            yield return meeting;
        }
    }

    public Task<Meeting?> FindMeetingAsync(Guid id, CancellationToken cancellationToken) =>
        _context.Meetings.SingleOrDefaultAsync(m => m.Id == id, cancellationToken);

    public async Task AddMeetingAsync(Meeting meeting, CancellationToken cancellationToken) =>
        await _context.Meetings.AddAsync(meeting, cancellationToken);

    public Task<Meeting?> FindMeetingByGoogleEventIdAsync(string eventId, CancellationToken cancellationToken) =>
        _context.Meetings.SingleOrDefaultAsync(m => m.GoogleEventId == eventId, cancellationToken);

    public async Task<IReadOnlyList<string>> GetCalendarIdsInUseAsync(CancellationToken cancellationToken)
    {
        var advisorIds = await _context.Meetings
            .Where(m => m.Status == "confirmed" && m.GoogleEventId != null && m.AdvisorId != null)
            .Select(m => m.AdvisorId!.Value)
            .Distinct()
            .ToArrayAsync(cancellationToken);
        var calendars = await _context.Advisors
            .Where(advisor => advisorIds.Contains(advisor.Id))
            .Select(advisor => advisor.CalendarId)
            .ToArrayAsync(cancellationToken);
        var unassigned = await _context.Meetings
            .AnyAsync(m => m.Status == "confirmed" && m.GoogleEventId != null && m.AdvisorId == null, cancellationToken);

        var ids = calendars
            .Where(id => !string.IsNullOrWhiteSpace(id))
            .Select(id => id!)
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .ToList();
        if (unassigned || calendars.Any(string.IsNullOrWhiteSpace)) ids.Add("primary");
        return ids;
    }

    public Task<CalendarSyncState?> FindCalendarSyncStateAsync(string calendarId, CancellationToken cancellationToken) =>
        _context.CalendarSyncStates.SingleOrDefaultAsync(state => state.CalendarId == calendarId, cancellationToken);

    public async Task SaveCalendarSyncStateAsync(string calendarId, string? syncToken, CancellationToken cancellationToken)
    {
        var state = await _context.CalendarSyncStates.SingleOrDefaultAsync(candidate => candidate.CalendarId == calendarId, cancellationToken);
        if (state is null)
        {
            state = new CalendarSyncState { CalendarId = calendarId };
            _context.CalendarSyncStates.Add(state);
        }

        state.SyncToken = syncToken;
        state.UpdatedAt = DateTimeOffset.UtcNow;
        await _context.SaveChangesAsync(cancellationToken);
    }

    public Task<Meeting?> FindMeetingByAttendeeTokenAsync(string token, CancellationToken cancellationToken) =>
        _context.Meetings.SingleOrDefaultAsync(m => m.AttendeeToken == token, cancellationToken);

    public async Task AddRemindersAsync(IEnumerable<MeetingReminder> reminders, CancellationToken cancellationToken) =>
        await _context.MeetingReminders.AddRangeAsync(reminders, cancellationToken);

    public async Task<IReadOnlyList<MeetingReminder>> GetRemindersAsync(Guid meetingId, CancellationToken cancellationToken) =>
        await _context.MeetingReminders.Where(r => r.MeetingId == meetingId).ToListAsync(cancellationToken);

    public async Task<IReadOnlyList<MeetingReminder>> GetDueRemindersAsync(DateTimeOffset now, CancellationToken cancellationToken) =>
        await _context.MeetingReminders
            .Where(r => r.Status == "pending" && r.SendAt <= now)
            .OrderBy(r => r.SendAt)
            .Take(50)
            .ToListAsync(cancellationToken);

    public Task DeleteRemindersAsync(IEnumerable<MeetingReminder> reminders, CancellationToken cancellationToken)
    {
        _context.MeetingReminders.RemoveRange(reminders);
        return Task.CompletedTask;
    }

    public async Task AddLeadActivityAsync(LeadActivity activity, CancellationToken cancellationToken) =>
        await _context.LeadActivities.AddAsync(activity, cancellationToken);

    public Task<T> ExecuteWithBookingLockAsync<T>(Func<Task<T>> action, CancellationToken cancellationToken) =>
        _context.Database.CreateExecutionStrategy().ExecuteAsync(async () =>
        {
            await using var transaction = await _context.Database.BeginTransactionAsync(cancellationToken);
            await _context.Database.ExecuteSqlRawAsync("SELECT pg_advisory_xact_lock(918273645)", cancellationToken);
            var result = await action();
            await transaction.CommitAsync(cancellationToken);
            return result;
        });

    public async Task<int> DeleteExpiredInvitationsAsync(DateTimeOffset expiredBefore, CancellationToken cancellationToken) =>
        await _context.MeetingInvitations
            .Where(i => !i.IsUsed && i.ExpiresAt != null && i.ExpiresAt < expiredBefore)
            .ExecuteDeleteAsync(cancellationToken);

    public async Task<int> DeleteClosedMeetingsAsync(DateTimeOffset before, CancellationToken cancellationToken)
    {
        var ids = await _context.Meetings
            .Where(m => m.Status != "confirmed" && m.StartsAt < before)
            .Select(m => m.Id)
            .ToListAsync(cancellationToken);
        if (ids.Count == 0) return 0;
        await _context.MeetingReminders.Where(r => ids.Contains(r.MeetingId)).ExecuteDeleteAsync(cancellationToken);
        return await _context.Meetings.Where(m => ids.Contains(m.Id)).ExecuteDeleteAsync(cancellationToken);
    }

    public Task SaveChangesAsync(CancellationToken cancellationToken) =>
        _context.SaveChangesAsync(cancellationToken);
}
