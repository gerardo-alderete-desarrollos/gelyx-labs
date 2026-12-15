using GelyxLabs.Application.Abstractions.Calendar;
using GelyxLabs.Application.Abstractions.Email;
using GelyxLabs.Application.Abstractions.Security;
using GelyxLabs.Application.Features.Meetings;
using GelyxLabs.Domain.Entities;
using Microsoft.Extensions.Configuration;
using NSubstitute;
using Xunit;

namespace GelyxLabs.UnitTests;

public sealed class MeetingRescheduleTests
{
    private static readonly IConfiguration Configuration = new ConfigurationBuilder()
        .AddInMemoryCollection(new Dictionary<string, string?>
        {
            ["Web:PublicBaseUrl"] = "https://gelyxs-labs.vercel.app",
            ["Leads:NotifyEmail"] = "gelyxlabs@gmail.com"
        })
        .Build();

    [Fact]
    public async Task AdminReschedule_FailsWhenMeetingIsCancelled()
    {
        var repository = Substitute.For<IMeetingsRepository>();
        var meeting = new Meeting { Status = "cancelled" };
        repository.FindMeetingAsync(meeting.Id, Arg.Any<CancellationToken>()).Returns(meeting);

        var handler = new RescheduleMeetingHandler(repository, Substitute.For<IGoogleCalendar>(),
            Substitute.For<IEmailQueue>(), Configuration, Substitute.For<ICurrentUserService>(), Substitute.For<IPermissionService>());
        var result = await handler.Handle(new RescheduleMeetingCommand(meeting.Id, DateTimeOffset.UtcNow.AddDays(1)), CancellationToken.None);

        Assert.True(result.IsFailure);
        Assert.Equal("meeting_cancelled", result.Error.Code);
    }

    [Fact]
    public async Task AdminReschedule_MovesMeetingUpdatesLeadAndEmailsAttendee()
    {
        var repository = Substitute.For<IMeetingsRepository>();
        var google = Substitute.For<IGoogleCalendar>();
        var emails = Substitute.For<IEmailQueue>();
        var meeting = new Meeting
        {
            Status = "confirmed",
            AttendeeEmail = "cliente@example.com",
            AttendeeToken = "manage-token",
            DurationMinutes = 60,
            StartsAt = DateTimeOffset.UtcNow.AddDays(5)
        };
        var lead = new Lead { Id = Guid.NewGuid() };
        meeting.LeadId = lead.Id;
        repository.FindMeetingAsync(meeting.Id, Arg.Any<CancellationToken>()).Returns(meeting);
        repository.GetAdvisorsAsync(true, Arg.Any<CancellationToken>()).Returns([new Advisor { Name = "Asesor", Email = "a@example.com" }]);
        repository.GetHolidaysAsync(null, Arg.Any<CancellationToken>()).Returns([]);
        repository.GetMeetingsInRangeAsync(Arg.Any<DateTimeOffset>(), Arg.Any<DateTimeOffset>(), Arg.Any<CancellationToken>()).Returns([]);
        repository.GetRemindersAsync(meeting.Id, Arg.Any<CancellationToken>()).Returns([]);
        repository.FindLeadAsync(lead.Id, Arg.Any<CancellationToken>()).Returns(lead);
        repository.FindMeetingTypeAsync("discovery", Arg.Any<CancellationToken>()).Returns(new MeetingType { Key = "discovery", Name = "Videollamada inicial", DurationMinutes = 60 });
        google.CreateEventAsync(Arg.Any<CalendarEvent>(), Arg.Any<CancellationToken>()).Returns(new CalendarEventResult("evt-1", "https://meet.example/x"));

        var slot = MeetingAvailability.Compute(DateTimeOffset.UtcNow, 30, 60, 1, [], []).First().Slots.First().StartsAt;
        var handler = new RescheduleMeetingHandler(repository, google, emails, Configuration, Substitute.For<ICurrentUserService>(), Substitute.For<IPermissionService>());
        var result = await handler.Handle(new RescheduleMeetingCommand(meeting.Id, slot), CancellationToken.None);

        Assert.True(result.IsSuccess);
        Assert.Equal(slot, meeting.StartsAt);
        Assert.Equal(slot, lead.MeetingAt);
        Assert.Equal("rescheduled", lead.MeetingStatus);
        Assert.Equal("evt-1", meeting.GoogleEventId);
        await emails.Received(1).EnqueueAsync(
            Arg.Is<EmailMessage>(m => m.To == "cliente@example.com" && m.HtmlBody.Contains("/reunion/manage-token")),
            Arg.Any<CancellationToken>());
        await emails.Received(1).EnqueueAsync(
            Arg.Is<EmailMessage>(m => m.To == "gelyxlabs@gmail.com"),
            Arg.Any<CancellationToken>());
    }
}
