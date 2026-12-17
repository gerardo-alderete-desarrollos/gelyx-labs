using GelyxLabs.Application.Abstractions.Audit;
using GelyxLabs.Application.Features.ClientProjects;
using GelyxLabs.Domain.Entities;
using Microsoft.Extensions.Configuration;
using NSubstitute;
using Xunit;

namespace GelyxLabs.UnitTests;

public sealed class ClientProjectsTests
{
    private static readonly IConfiguration Configuration = new ConfigurationBuilder()
        .AddInMemoryCollection(new Dictionary<string, string?> { ["Web:PublicBaseUrl"] = "https://gelyxs-labs.vercel.app" })
        .Build();

    [Fact]
    public void Template_HasRequiredItemsAndProgress()
    {
        var intakeId = Guid.NewGuid();
        var items = IntakeTemplate.CreateItems(intakeId).ToList();
        Assert.Equal(IntakeTemplate.DefaultItems.Length, items.Count);
        Assert.All(items, i => Assert.Equal(intakeId, i.IntakeId));
        Assert.All(items, i => Assert.Equal("pending", i.Status));
        Assert.Equal(items.OrderBy(i => i.SortOrder).Select(i => i.SortOrder), items.Select(i => i.SortOrder));

        var (total, done) = IntakeTemplate.Progress(items);
        Assert.True(total > 0);
        Assert.Equal(0, done);

        items.First(i => i.IsRequired).Status = "received";
        var (_, doneAfter) = IntakeTemplate.Progress(items);
        Assert.Equal(1, doneAfter);
    }

    [Fact]
    public async Task ReviewIntake_ApprovesThroughTheTrackedIntakeAndReturnsApprovedStatus()
    {
        var repository = Substitute.For<IClientProjectsRepository>();
        var project = new ClientProject { Name = "Acme" };
        var intake = new ProjectIntake { ClientProjectId = project.Id, Token = "tok", Status = "submitted" };
        repository.FindProjectAsync(project.Id, Arg.Any<CancellationToken>()).Returns(project);
        // The read-only lookup returns a detached copy; the review must use the tracked one.
        repository.FindIntakeByProjectAsync(project.Id, Arg.Any<CancellationToken>()).Returns(new ProjectIntake { ClientProjectId = project.Id, Token = "tok", Status = "submitted" });
        repository.FindIntakeForUpdateAsync(project.Id, Arg.Any<CancellationToken>()).Returns(intake);
        repository.GetIntakeItemsAsync(intake.Id, Arg.Any<CancellationToken>()).Returns(new List<ProjectIntakeItem>());

        var handler = new ReviewIntakeHandler(repository, Substitute.For<IProjectStatusAutomation>(), Substitute.For<IAuditLogger>(), Configuration);
        var result = await handler.Handle(new ReviewIntakeCommand(project.Id, true), CancellationToken.None);

        Assert.True(result.IsSuccess);
        Assert.Equal("approved", intake.Status);
        Assert.NotNull(intake.ApprovedAt);
        Assert.Equal("approved", result.Value!.Intake!.Status);
        await repository.Received(1).FindIntakeForUpdateAsync(project.Id, Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task CreateProject_BuildsProjectIntakeFromLead()
    {
        var repository = Substitute.For<IClientProjectsRepository>();
        var audit = Substitute.For<IAuditLogger>();
        var lead = new Lead
        {
            Name = "Acme",
            Email = "acme@example.com",
            Company = "Acme SA",
            QuoteJson = """{"supportPlanName":"Negocio","subtotal":6990}"""
        };
        repository.FindLeadAsync(lead.Id, Arg.Any<CancellationToken>()).Returns(lead);
        ProjectIntake? savedIntake = null;
        await repository.AddIntakeAsync(Arg.Do<ProjectIntake>(i => savedIntake = i), Arg.Any<CancellationToken>());
        repository.FindIntakeByProjectAsync(Arg.Any<Guid>(), Arg.Any<CancellationToken>())
            .Returns(_ => savedIntake);
        repository.GetIntakeItemsAsync(Arg.Any<Guid>(), Arg.Any<CancellationToken>())
            .Returns(_ => IntakeTemplate.CreateItems(savedIntake!.Id).ToList());

        var handler = new CreateClientProjectHandler(repository, audit, Configuration);
        var result = await handler.Handle(new CreateClientProjectCommand(lead.Id), CancellationToken.None);

        Assert.True(result.IsSuccess);
        Assert.Equal("Acme SA", result.Value!.Name);
        Assert.Equal("Negocio", result.Value.SupportPlanName);
        Assert.NotNull(result.Value.Intake);
        Assert.StartsWith("https://gelyxs-labs.vercel.app/insumos/", result.Value.Intake!.IntakeUrl);
        Assert.True(result.Value.Intake.RequiredTotal > 0);
        await audit.Received(1).LogAsync("client_project.created", Arg.Any<string>(), Arg.Any<string>(), Arg.Any<Dictionary<string, object?>>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task CreateProject_FailsWhenLeadDoesNotExist()
    {
        var repository = Substitute.For<IClientProjectsRepository>();
        repository.FindLeadAsync(Arg.Any<Guid>(), Arg.Any<CancellationToken>()).Returns((Lead?)null);
        var handler = new CreateClientProjectHandler(repository, Substitute.For<IAuditLogger>(), Configuration);
        var result = await handler.Handle(new CreateClientProjectCommand(Guid.NewGuid()), CancellationToken.None);
        Assert.True(result.IsFailure);
        Assert.Equal("lead_not_found", result.Error.Code);
    }

    [Fact]
    public async Task SubmitIntake_FailsWhileRequiredItemsArePending()
    {
        var repository = Substitute.For<IClientProjectsRepository>();
        var intake = new ProjectIntake { Token = "tok", Status = "in_progress" };
        repository.FindIntakeByTokenAsync("tok", Arg.Any<CancellationToken>()).Returns(intake);
        repository.GetIntakeItemsAsync(intake.Id, Arg.Any<CancellationToken>())
            .Returns(IntakeTemplate.CreateItems(intake.Id).ToList());

        var handler = new SubmitIntakeHandler(repository,
            Substitute.For<GelyxLabs.Application.Abstractions.Email.IEmailQueue>(),
            new ConfigurationBuilder().Build());
        var result = await handler.Handle(new SubmitIntakeCommand("tok"), CancellationToken.None);

        Assert.True(result.IsFailure);
        Assert.Equal("intake_required_pending", result.Error.Code);
        Assert.Equal("in_progress", intake.Status);
    }

    [Fact]
    public async Task SaveItem_MarksReceivedAndOpensIntake()
    {
        var repository = Substitute.For<IClientProjectsRepository>();
        var intake = new ProjectIntake { Token = "tok", Status = "pending" };
        var item = new ProjectIntakeItem { IntakeId = intake.Id, Label = "Logo", IsRequired = true };
        repository.FindIntakeByTokenAsync("tok", Arg.Any<CancellationToken>()).Returns(intake);
        repository.FindIntakeItemAsync(item.Id, Arg.Any<CancellationToken>()).Returns(item);

        var handler = new SaveIntakeItemHandler(repository);
        var result = await handler.Handle(new SaveIntakeItemCommand("tok", item.Id, "https://drive.example/logo.svg"), CancellationToken.None);

        Assert.True(result.IsSuccess);
        Assert.Equal("received", item.Status);
        Assert.Equal("https://drive.example/logo.svg", item.Value);
        Assert.Equal("in_progress", intake.Status);
    }
}

public sealed class IntakeRemindersTests
{
    [Fact]
    public void ShouldRemind_OnlyForIncompleteIntakesEveryThreeDaysUpToTwoTimes()
    {
        var now = new DateTimeOffset(2026, 12, 15, 12, 0, 0, TimeSpan.Zero);
        var intake = new ProjectIntake { CreatedAt = now.AddDays(-4) };
        Assert.True(IntakeReminders.ShouldRemind(intake, now));
        Assert.False(IntakeReminders.ShouldRemind(intake, now.AddDays(-2)));

        intake.ReminderCount = 1;
        intake.LastReminderAt = now.AddDays(-1);
        Assert.False(IntakeReminders.ShouldRemind(intake, now));
        intake.LastReminderAt = now.AddDays(-3);
        Assert.True(IntakeReminders.ShouldRemind(intake, now));

        intake.ReminderCount = 2;
        Assert.False(IntakeReminders.ShouldRemind(intake, now));

        intake.ReminderCount = 0;
        intake.Status = "submitted";
        Assert.False(IntakeReminders.ShouldRemind(intake, now));
    }
}

public sealed class MessagingAndMaintenanceTests
{
    [Theory]
    [InlineData("5562300984", "525562300984")]
    [InlineData("+52 55 6230 0984", "525562300984")]
    [InlineData("521 55 6230 0984", "525562300984")]
    [InlineData("123", null)]
    [InlineData(null, null)]
    public void WhatsAppPhone_NormalizesMexicanNumbers(string? input, string? expected) =>
        Assert.Equal(expected, GelyxLabs.Application.Abstractions.Messaging.WhatsAppPhone.Normalize(input));

    [Fact]
    public void MaintenanceIsDueEvery24Hours()
    {
        var now = DateTimeOffset.UtcNow;
        Assert.True(GelyxLabs.Application.Features.Meetings.MeetingReminders.IsMaintenanceDue(null, now, TimeSpan.FromHours(24)));
        Assert.False(GelyxLabs.Application.Features.Meetings.MeetingReminders.IsMaintenanceDue(now.AddHours(-2), now, TimeSpan.FromHours(24)));
        Assert.True(GelyxLabs.Application.Features.Meetings.MeetingReminders.IsMaintenanceDue(now.AddHours(-25), now, TimeSpan.FromHours(24)));
    }
}
