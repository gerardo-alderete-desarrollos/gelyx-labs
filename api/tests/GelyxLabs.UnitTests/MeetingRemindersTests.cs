using GelyxLabs.Application.Abstractions.Calendar;
using GelyxLabs.Application.Features.Meetings;
using GelyxLabs.Domain.Entities;
using Microsoft.Extensions.Configuration;
using NSubstitute;
using Xunit;

namespace GelyxLabs.UnitTests;

public sealed class MeetingRemindersTests
{
    private static readonly DateTimeOffset Now = new(2026, 12, 15, 10, 0, 0, TimeSpan.Zero);

    [Fact]
    public void Create_SchedulesAllFutureReminders()
    {
        var reminders = MeetingReminders.Create(Guid.NewGuid(), Now.AddHours(26), Now);
        Assert.Equal(["24h", "1h", "30m", "15m"], reminders.Select(r => r.Kind));
        Assert.All(reminders, r => Assert.Equal("pending", r.Status));
        Assert.Equal(Now.AddHours(2), reminders[0].SendAt);
    }

    [Fact]
    public void Create_SkipsRemindersInThePast()
    {
        var reminders = MeetingReminders.Create(Guid.NewGuid(), Now.AddHours(2), Now);
        Assert.Equal(["1h", "30m", "15m"], reminders.Select(r => r.Kind));
    }

    [Fact]
    public void Create_SchedulesNothingForImminentMeetings()
    {
        Assert.Empty(MeetingReminders.Create(Guid.NewGuid(), Now.AddMinutes(10), Now));
    }

    [Fact]
    public void ShouldMarkDone_OnlyForConfirmedMeetingsThatEnded()
    {
        var meeting = new Meeting { Status = "confirmed", StartsAt = Now.AddHours(-2), DurationMinutes = 60 };
        Assert.True(MeetingReminders.ShouldMarkDone(meeting, Now));
        Assert.False(MeetingReminders.ShouldMarkDone(meeting, Now.AddHours(-2).AddMinutes(30)));
        meeting.Status = "cancelled";
        Assert.False(MeetingReminders.ShouldMarkDone(meeting, Now));
    }

    [Fact]
    public async Task Cancel_FailsWithinTheLastHour()
    {
        var repository = Substitute.For<IMeetingsRepository>();
        var meeting = new Meeting
        {
            AttendeeToken = "tok",
            Status = "confirmed",
            StartsAt = DateTimeOffset.UtcNow.AddMinutes(30)
        };
        repository.FindMeetingByAttendeeTokenAsync("tok", Arg.Any<CancellationToken>()).Returns(meeting);

        var handler = new CancelPublicMeetingHandler(repository, Substitute.For<IGoogleCalendar>(),
            Substitute.For<GelyxLabs.Application.Abstractions.Email.IEmailQueue>(),
            new Microsoft.Extensions.Configuration.ConfigurationBuilder().Build(),
            Substitute.For<GelyxLabs.Application.Features.Notifications.INotificationService>());
        var result = await handler.Handle(new CancelPublicMeetingCommand("tok"), CancellationToken.None);

        Assert.True(result.IsFailure);
        Assert.Equal("meeting_change_too_late", result.Error.Code);
        Assert.Equal("confirmed", meeting.Status);
    }

    [Fact]
    public async Task Cancel_SucceedsOutsideTheLastHourAndCancelsReminders()
    {
        var repository = Substitute.For<IMeetingsRepository>();
        var meeting = new Meeting
        {
            AttendeeToken = "tok",
            Status = "confirmed",
            StartsAt = DateTimeOffset.UtcNow.AddHours(3)
        };
        var reminder = new MeetingReminder { MeetingId = meeting.Id, Kind = "1h", Status = "pending" };
        meeting.AttendeeToken = "manage-token";
        repository.FindMeetingByAttendeeTokenAsync("tok", Arg.Any<CancellationToken>()).Returns(meeting);
        repository.GetRemindersAsync(meeting.Id, Arg.Any<CancellationToken>()).Returns([reminder]);
        var emailQueue = Substitute.For<GelyxLabs.Application.Abstractions.Email.IEmailQueue>();

        var handler = new CancelPublicMeetingHandler(repository, Substitute.For<IGoogleCalendar>(), emailQueue,
            new Microsoft.Extensions.Configuration.ConfigurationBuilder()
                .AddInMemoryCollection(new Dictionary<string, string?> { ["Web:PublicBaseUrl"] = "https://gelyxs-labs.vercel.app" })
                .Build(),
            Substitute.For<GelyxLabs.Application.Features.Notifications.INotificationService>());
        var result = await handler.Handle(new CancelPublicMeetingCommand("tok"), CancellationToken.None);

        Assert.True(result.IsSuccess);
        Assert.Equal("cancelled", meeting.Status);
        Assert.Equal("cancelled", reminder.Status);
        await emailQueue.Received(1).EnqueueAsync(
            Arg.Is<GelyxLabs.Application.Abstractions.Email.EmailMessage>(m => m.HtmlBody.Contains("/reunion/manage-token")),
            Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task GetPublicMeeting_DisablesChangesWithinTheLastHour()
    {
        var repository = Substitute.For<IMeetingsRepository>();
        var meeting = new Meeting { AttendeeToken = "tok", Status = "confirmed", StartsAt = DateTimeOffset.UtcNow.AddMinutes(45) };
        repository.FindMeetingByAttendeeTokenAsync("tok", Arg.Any<CancellationToken>()).Returns(meeting);

        var handler = new GetPublicMeetingHandler(repository);
        var result = await handler.Handle(new GetPublicMeetingQuery("tok"), CancellationToken.None);

        Assert.True(result.IsSuccess);
        Assert.False(result.Value!.CanChange);
        Assert.Empty(result.Value.AvailableDays);
    }
}
