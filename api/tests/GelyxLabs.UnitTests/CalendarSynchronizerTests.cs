using GelyxLabs.Application.Abstractions.Calendar;
using GelyxLabs.Application.Features.Meetings;
using GelyxLabs.Application.Features.Notifications;
using GelyxLabs.Domain.Entities;
using NSubstitute;
using Xunit;

namespace GelyxLabs.UnitTests;

public sealed class CalendarSynchronizerTests
{
    [Fact]
    public async Task CancelledGoogleEvent_CancelsTheMeetingAndStoresTheNextSyncToken()
    {
        var repository = Substitute.For<IMeetingsRepository>();
        var calendar = Substitute.For<IGoogleCalendar>();
        var notifications = Substitute.For<INotificationService>();
        var meeting = new Meeting
        {
            Status = "confirmed",
            StartsAt = DateTimeOffset.UtcNow.AddDays(1),
            GoogleEventId = "evt-1",
            AttendeeName = "Ana"
        };
        var reminder = new MeetingReminder { MeetingId = meeting.Id, Status = "pending" };

        repository.GetCalendarIdsInUseAsync(Arg.Any<CancellationToken>()).Returns(["primary"]);
        repository.FindCalendarSyncStateAsync("primary", Arg.Any<CancellationToken>()).Returns((CalendarSyncState?)null);
        calendar.GetEventChangesAsync("primary", null, Arg.Any<CancellationToken>())
            .Returns(new CalendarEventChanges([new CalendarEventChange("evt-1", "cancelled", null, null, null)], "next-token"));
        repository.FindMeetingByGoogleEventIdAsync("evt-1", Arg.Any<CancellationToken>()).Returns(meeting);
        repository.GetRemindersAsync(meeting.Id, Arg.Any<CancellationToken>()).Returns([reminder]);

        var synchronizer = new CalendarSynchronizer(repository, calendar, notifications);
        var applied = await synchronizer.SyncAsync(CancellationToken.None);

        Assert.Equal(1, applied);
        Assert.Equal("cancelled", meeting.Status);
        Assert.Equal("cancelled", reminder.Status);
        await repository.Received(1).SaveChangesAsync(Arg.Any<CancellationToken>());
        await repository.Received(1).SaveCalendarSyncStateAsync("primary", "next-token", Arg.Any<CancellationToken>());
        await notifications.Received(1).NotifyAsync(
            Arg.Is<NotificationRequest>(request => request.Type == "meeting.cancelled" && request.Permission == "meetings.read"),
            Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task MovedGoogleEvent_ReschedulesTheMeetingAndRecreatesReminders()
    {
        var repository = Substitute.For<IMeetingsRepository>();
        var calendar = Substitute.For<IGoogleCalendar>();
        var notifications = Substitute.For<INotificationService>();
        var originalStart = DateTimeOffset.UtcNow.AddDays(2);
        var newStart = originalStart.AddHours(3);
        var meeting = new Meeting
        {
            Status = "confirmed",
            StartsAt = originalStart,
            DurationMinutes = 60,
            GoogleEventId = "evt-2",
            AttendeeName = "Luis"
        };

        repository.GetCalendarIdsInUseAsync(Arg.Any<CancellationToken>()).Returns(["primary"]);
        repository.FindCalendarSyncStateAsync("primary", Arg.Any<CancellationToken>()).Returns((CalendarSyncState?)null);
        calendar.GetEventChangesAsync("primary", null, Arg.Any<CancellationToken>())
            .Returns(new CalendarEventChanges(
                [new CalendarEventChange("evt-2", "confirmed", newStart, newStart.AddMinutes(45), "Reunión")],
                "next-token"));
        repository.FindMeetingByGoogleEventIdAsync("evt-2", Arg.Any<CancellationToken>()).Returns(meeting);
        repository.GetRemindersAsync(meeting.Id, Arg.Any<CancellationToken>()).Returns([]);

        var synchronizer = new CalendarSynchronizer(repository, calendar, notifications);
        var applied = await synchronizer.SyncAsync(CancellationToken.None);

        Assert.Equal(1, applied);
        Assert.Equal(newStart, meeting.StartsAt);
        Assert.Equal(45, meeting.DurationMinutes);
        await repository.Received(1).AddRemindersAsync(Arg.Any<IEnumerable<MeetingReminder>>(), Arg.Any<CancellationToken>());
        await notifications.Received(1).NotifyAsync(
            Arg.Is<NotificationRequest>(request => request.Type == "meeting.rescheduled"),
            Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task InvalidSyncToken_IsClearedWithoutApplyingChanges()
    {
        var repository = Substitute.For<IMeetingsRepository>();
        var calendar = Substitute.For<IGoogleCalendar>();
        var state = new CalendarSyncState { CalendarId = "primary", SyncToken = "expired" };

        repository.GetCalendarIdsInUseAsync(Arg.Any<CancellationToken>()).Returns(["primary"]);
        repository.FindCalendarSyncStateAsync("primary", Arg.Any<CancellationToken>()).Returns(state);
        calendar.GetEventChangesAsync("primary", "expired", Arg.Any<CancellationToken>())
            .Returns(new CalendarEventChanges([], null, SyncTokenInvalid: true));

        var synchronizer = new CalendarSynchronizer(repository, calendar, Substitute.For<INotificationService>());
        var applied = await synchronizer.SyncAsync(CancellationToken.None);

        Assert.Equal(0, applied);
        await repository.Received(1).SaveCalendarSyncStateAsync("primary", null, Arg.Any<CancellationToken>());
    }
}
