using GelyxLabs.Application.Abstractions.Audit;
using GelyxLabs.Application.Abstractions.Email;
using GelyxLabs.Application.Features.Meetings;
using GelyxLabs.Domain.Entities;
using Microsoft.Extensions.Configuration;
using NSubstitute;
using Xunit;

namespace GelyxLabs.UnitTests;

public sealed class MeetingEligibilityTests
{
    private static readonly DateTimeOffset Now = new(2026, 12, 15, 12, 0, 0, TimeSpan.FromHours(-6));

    private static MeetingType Type(string key) => new() { Key = key, Name = key, DurationMinutes = 60 };

    private static Meeting Confirmed(string typeKey, DateTimeOffset? startsAt = null) => new()
    {
        MeetingTypeKey = typeKey,
        Status = "confirmed",
        StartsAt = startsAt ?? Now.AddDays(1)
    };

    private static Lead Lead() => new() { Name = "Ana", Email = "ana@example.com" };

    private static ClientProject Project(string status) => new() { Name = "Proyecto", Status = status };

    [Fact]
    public void Discovery_BlockedWhenAlreadyScheduledOrDone()
    {
        var blocked = MeetingEligibility.Check(Type("discovery"), Lead(), [Confirmed("discovery")], null, null, Now);
        Assert.False(blocked.IsEligible);

        var cancelled = Confirmed("discovery");
        cancelled.Status = "cancelled";
        var allowed = MeetingEligibility.Check(Type("discovery"), Lead(), [cancelled], null, null, Now);
        Assert.True(allowed.IsEligible);

        var none = MeetingEligibility.Check(Type("discovery"), Lead(), [], null, null, Now);
        Assert.True(none.IsEligible);
    }

    [Fact]
    public void FirstReview_RequiresProject()
    {
        var without = MeetingEligibility.Check(Type("first_review"), Lead(), [], null, null, Now);
        Assert.False(without.IsEligible);
        Assert.Contains("proyecto", without.Reason);

        var with = MeetingEligibility.Check(Type("first_review"), Lead(), [], Project("in_development"), null, Now);
        Assert.True(with.IsEligible);
    }

    [Fact]
    public void Delivery_RequiresDevelopmentStage()
    {
        var blocked = MeetingEligibility.Check(Type("delivery"), Lead(), [], Project("intake"), null, Now);
        Assert.False(blocked.IsEligible);

        var allowed = MeetingEligibility.Check(Type("delivery"), Lead(), [], Project("in_development"), null, Now);
        Assert.True(allowed.IsEligible);
    }

    [Fact]
    public void SupportReport_RequiresReportPlanAndMonthlyDedupe()
    {
        var noPlan = MeetingEligibility.Check(Type("support_report"), Lead(), [], Project("support"), "Esencial", Now);
        Assert.False(noPlan.IsEligible);

        var withPlan = MeetingEligibility.Check(Type("support_report"), Lead(), [], Project("support"), "Premium", Now);
        Assert.True(withPlan.IsEligible);

        var thisMonth = MeetingEligibility.Check(Type("support_report"), Lead(), [Confirmed("support_report", Now.AddDays(2))], Project("support"), "Negocio", Now);
        Assert.False(thisMonth.IsEligible);
        Assert.Contains("mes", thisMonth.Reason);

        var previousMonth = Confirmed("support_report", Now.AddDays(-20));
        var nextMonth = MeetingEligibility.Check(Type("support_report"), Lead(), [previousMonth], Project("support"), "Negocio", Now);
        Assert.True(nextMonth.IsEligible);
    }

    [Fact]
    public async Task SendInvitation_EmailsTheBookingLink()
    {
        var repository = Substitute.For<IMeetingsRepository>();
        var emails = Substitute.For<IEmailQueue>();
        var audit = Substitute.For<IAuditLogger>();
        var configuration = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?> { ["Web:PublicBaseUrl"] = "https://gelyxs-labs.vercel.app" })
            .Build();
        var lead = Lead();
        repository.FindLeadAsync(lead.Id, Arg.Any<CancellationToken>()).Returns(lead);
        repository.FindMeetingTypeAsync("discovery", Arg.Any<CancellationToken>()).Returns(Type("discovery"));
        repository.GetMeetingsByLeadAsync(lead.Id, Arg.Any<CancellationToken>()).Returns([]);
        repository.FindProjectByLeadAsync(lead.Id, Arg.Any<CancellationToken>()).Returns((ClientProject?)null);

        var handler = new SendMeetingInvitationHandler(repository, emails, audit, configuration);
        var result = await handler.Handle(new SendMeetingInvitationCommand(lead.Id, "discovery"), CancellationToken.None);

        Assert.True(result.IsSuccess);
        Assert.Contains("/agendar/", result.Value!.BookingUrl);
        await emails.Received(1).EnqueueAsync(
            Arg.Is<EmailMessage>(m => m.To == "ana@example.com" && m.HtmlBody.Contains("/agendar/")),
            Arg.Any<CancellationToken>());
        await repository.Received(1).AddInvitationAsync(Arg.Any<MeetingInvitation>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task SendInvitation_RejectsIneligibleType()
    {
        var repository = Substitute.For<IMeetingsRepository>();
        var lead = Lead();
        repository.FindLeadAsync(lead.Id, Arg.Any<CancellationToken>()).Returns(lead);
        repository.FindMeetingTypeAsync("discovery", Arg.Any<CancellationToken>()).Returns(Type("discovery"));
        repository.GetMeetingsByLeadAsync(lead.Id, Arg.Any<CancellationToken>()).Returns([Confirmed("discovery")]);

        var handler = new SendMeetingInvitationHandler(repository, Substitute.For<IEmailQueue>(), Substitute.For<IAuditLogger>(),
            new ConfigurationBuilder().Build());
        var result = await handler.Handle(new SendMeetingInvitationCommand(lead.Id, "discovery"), CancellationToken.None);

        Assert.True(result.IsFailure);
        Assert.Equal("meeting_type_not_allowed", result.Error.Code);
    }
}
