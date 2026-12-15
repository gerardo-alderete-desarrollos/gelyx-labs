using GelyxLabs.Application.Abstractions.Calendar;
using GelyxLabs.Application.Abstractions.Email;
using GelyxLabs.Application.Features.Meetings;
using GelyxLabs.Application.Features.Notifications;
using GelyxLabs.Domain.Entities;
using Microsoft.Extensions.Configuration;
using NSubstitute;
using Xunit;

namespace GelyxLabs.UnitTests;

public sealed class BookMeetingTests
{
    private static readonly IConfiguration Configuration = new ConfigurationBuilder()
        .AddInMemoryCollection(new Dictionary<string, string?> { ["Leads:NotifyEmail"] = "gelyxlabs@gmail.com" })
        .Build();

    private static DateTimeOffset FirstAvailableSlot()
    {
        var days = MeetingAvailability.Compute(DateTimeOffset.UtcNow, 30, 60, 1, [], []);
        return days.First().Slots.First().StartsAt;
    }

    private static (IMeetingsRepository Repo, MeetingInvitation Invitation, MeetingType Type) SetUp()
    {
        var repo = Substitute.For<IMeetingsRepository>();
        var invitation = new MeetingInvitation { LeadId = Guid.NewGuid(), MeetingTypeKey = "discovery", Token = "tok" };
        var type = new MeetingType { Key = "discovery", Name = "Videollamada inicial", DurationMinutes = 60, ExtensionMinutes = 30 };
        repo.FindInvitationByTokenAsync("tok", Arg.Any<CancellationToken>()).Returns(invitation);
        repo.FindMeetingTypeAsync("discovery", Arg.Any<CancellationToken>()).Returns(type);
        var advisor = new Advisor { Name = "Asesor", Email = "asesor@example.com", CalendarId = "asesor@example.com" };
        repo.GetAdvisorsAsync(true, Arg.Any<CancellationToken>()).Returns([advisor]);
        repo.FindAdvisorAsync(advisor.Id, Arg.Any<CancellationToken>()).Returns(advisor);
        repo.GetHolidaysAsync(null, Arg.Any<CancellationToken>()).Returns([]);
        repo.GetMeetingsInRangeAsync(Arg.Any<DateTimeOffset>(), Arg.Any<DateTimeOffset>(), Arg.Any<CancellationToken>()).Returns([]);
        repo.FindLeadAsync(invitation.LeadId, Arg.Any<CancellationToken>()).Returns(new Lead { Id = invitation.LeadId, Name = "Ana", Email = "ana@example.com" });
        // The lock helper just runs the action in the unit test (the transaction is a database concern).
        repo.ExecuteWithBookingLockAsync(Arg.Any<Func<Task<Meeting?>>>(), Arg.Any<CancellationToken>())
            .Returns(call => call.Arg<Func<Task<Meeting?>>>()());
        return (repo, invitation, type);
    }

    [Fact]
    public async Task Book_CreatesCalendarEventAndStoresItsId()
    {
        var (repo, invitation, _) = SetUp();
        var emails = Substitute.For<IEmailQueue>();
        var calendar = Substitute.For<IGoogleCalendar>();
        calendar.CreateEventAsync(Arg.Any<CalendarEvent>(), Arg.Any<CancellationToken>())
            .Returns(new CalendarEventResult("evt-123", "https://meet.google.com/abc"));

        var handler = new BookMeetingHandler(repo, emails, calendar, Configuration, Substitute.For<INotificationService>());
        var result = await handler.Handle(new BookMeetingCommand("tok", "Ana", "ana@example.com", "555", FirstAvailableSlot()), CancellationToken.None);

        Assert.True(result.IsSuccess);
        Assert.True(invitation.IsUsed);
        await calendar.Received(1).CreateEventAsync(
            Arg.Is<CalendarEvent>(e => e.CalendarId == "asesor@example.com" && e.AttendeeEmail == "ana@example.com"),
            Arg.Any<CancellationToken>());
        await repo.Received().AddMeetingAsync(Arg.Is<Meeting>(m => m.GoogleEventId == "evt-123"), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Book_StillSucceedsWhenCalendarFails()
    {
        var (repo, invitation, _) = SetUp();
        var emails = Substitute.For<IEmailQueue>();
        var calendar = Substitute.For<IGoogleCalendar>();
        calendar.CreateEventAsync(Arg.Any<CalendarEvent>(), Arg.Any<CancellationToken>())
            .Returns<Task<CalendarEventResult?>>(_ => throw new InvalidOperationException("google down"));

        var handler = new BookMeetingHandler(repo, emails, calendar, Configuration, Substitute.For<INotificationService>());
        var result = await handler.Handle(new BookMeetingCommand("tok", "Ana", "ana@example.com", "555", FirstAvailableSlot()), CancellationToken.None);

        Assert.True(result.IsSuccess);
        Assert.True(invitation.IsUsed);
    }

    [Fact]
    public async Task Book_RejectsSlotOutsideBusinessHours()
    {
        var (repo, _, _) = SetUp();
        var handler = new BookMeetingHandler(repo, Substitute.For<IEmailQueue>(), Substitute.For<IGoogleCalendar>(), Configuration, Substitute.For<INotificationService>());
        // Sunday-like or 3am slot: just pick a known Sunday 10:00 local.
        var sunday = new DateTimeOffset(2026, 12, 20, 10, 0, 0, TimeSpan.FromHours(-6));
        var result = await handler.Handle(new BookMeetingCommand("tok", "Ana", "ana@example.com", "555", sunday), CancellationToken.None);
        Assert.True(result.IsFailure);
        Assert.Equal("meeting_slot_unavailable", result.Error.Code);
    }

    [Fact]
    public async Task Book_SecondTimeWithSameInvitationFails()
    {
        var (repo, invitation, _) = SetUp();
        invitation.IsUsed = true;
        var handler = new BookMeetingHandler(repo, Substitute.For<IEmailQueue>(), Substitute.For<IGoogleCalendar>(), Configuration, Substitute.For<INotificationService>());
        var result = await handler.Handle(new BookMeetingCommand("tok", "Ana", "ana@example.com", "555", FirstAvailableSlot()), CancellationToken.None);
        Assert.True(result.IsFailure);
        Assert.Equal("meeting_invitation_used", result.Error.Code);
    }
}
