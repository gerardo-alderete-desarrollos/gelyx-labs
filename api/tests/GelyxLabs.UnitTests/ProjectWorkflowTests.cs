using GelyxLabs.Application.Abstractions.Audit;
using GelyxLabs.Application.Features.ClientProjects;
using GelyxLabs.Domain.Entities;
using NSubstitute;
using Xunit;

namespace GelyxLabs.UnitTests;

public sealed class ProjectWorkflowTests
{
    private static readonly ProjectSignals Nothing = new(false, false, false, false);

    [Fact]
    public void NextStatus_AdvancesThroughTheLifecycle()
    {
        Assert.Equal("intake", ProjectWorkflow.NextStatus("quoted", new ProjectSignals(true, false, false, false)));
        Assert.Equal("in_development", ProjectWorkflow.NextStatus("intake", new ProjectSignals(true, true, true, false)));
        Assert.Equal("delivery", ProjectWorkflow.NextStatus("first_review", new ProjectSignals(true, true, true, true)));
        Assert.Equal("support", ProjectWorkflow.NextStatus("done", Nothing));
        Assert.Null(ProjectWorkflow.NextStatus("delivery", new ProjectSignals(true, true, true, true)));
    }

    [Fact]
    public void NextStatus_RequiresBothIntakeApprovalAndTheFirstPayment()
    {
        Assert.Null(ProjectWorkflow.NextStatus("intake", new ProjectSignals(true, true, false, false)));
        Assert.Null(ProjectWorkflow.NextStatus("intake", new ProjectSignals(true, false, true, false)));
        Assert.Null(ProjectWorkflow.NextStatus("quoted", Nothing));
    }

    [Fact]
    public void NextStatus_DoesNotSkipToDevelopmentFromQuoted()
    {
        Assert.Equal("intake", ProjectWorkflow.NextStatus("quoted", new ProjectSignals(true, true, true, true)));
    }

    [Fact]
    public void IsForward_RespectsTheCanonicalOrder()
    {
        Assert.True(ProjectWorkflow.IsForward("quoted", "intake"));
        Assert.True(ProjectWorkflow.IsForward("support", "no_support"));
        Assert.False(ProjectWorkflow.IsForward("in_development", "intake"));
        Assert.False(ProjectWorkflow.IsForward("done", "done"));
    }

    [Fact]
    public void MilestonesTriggeredBy_ReturnsOnlyPendingMilestonesOfThatStatus()
    {
        var milestones = new[]
        {
            new PaymentMilestone { TriggerType = "status", TriggerStatus = "intake", Status = "pending" },
            new PaymentMilestone { TriggerType = "status", TriggerStatus = "intake", Status = "paid" },
            new PaymentMilestone { TriggerType = "status", TriggerStatus = "delivery", Status = "pending" },
            new PaymentMilestone { TriggerType = "manual", TriggerStatus = "intake", Status = "pending" },
        };

        var triggered = ProjectWorkflow.MilestonesTriggeredBy("intake", milestones);

        Assert.Single(triggered);
        Assert.Same(milestones[0], triggered[0]);
    }

    [Fact]
    public void WarrantyExpired_AfterNinetyDays()
    {
        var now = new DateTimeOffset(2026, 12, 15, 12, 0, 0, TimeSpan.Zero);

        Assert.False(ProjectWorkflow.WarrantyExpired(null, now));
        Assert.False(ProjectWorkflow.WarrantyExpired(now.AddDays(-89), now));
        Assert.True(ProjectWorkflow.WarrantyExpired(now.AddDays(-90), now));
    }
}

public sealed class ProjectStatusAutomationTests
{
    private static (ProjectStatusAutomation Automation, ClientProject Project, IFinalQuotesRepository Quotes, IClientProjectsRepository Projects) Create()
    {
        var projects = Substitute.For<IClientProjectsRepository>();
        var quotes = Substitute.For<IFinalQuotesRepository>();
        var project = new ClientProject { Status = "quoted" };
        projects.FindProjectAsync(project.Id, Arg.Any<CancellationToken>()).Returns(project);
        quotes.GetFinalQuotesAsync(project.Id, Arg.Any<CancellationToken>()).Returns([]);
        quotes.GetMilestonesForUpdateAsync(project.Id, Arg.Any<CancellationToken>()).Returns([]);
        quotes.GetReceiptsAsync(project.Id, Arg.Any<CancellationToken>()).Returns([]);
        var automation = new ProjectStatusAutomation(projects, quotes, Substitute.For<IAuditLogger>());
        return (automation, project, quotes, projects);
    }

    [Fact]
    public async Task Advance_MovesToIntakeWhenTheQuoteIsSignedAndTriggersItsMilestone()
    {
        var (automation, project, quotes, _) = Create();
        quotes.GetFinalQuotesAsync(project.Id, Arg.Any<CancellationToken>())
            .Returns([new FinalQuote { Status = FinalQuoteStatuses.SignedBoth }]);
        var triggered = new PaymentMilestone { Status = "pending", TriggerType = "status", TriggerStatus = "intake", SortOrder = 0 };
        quotes.GetMilestonesForUpdateAsync(project.Id, Arg.Any<CancellationToken>()).Returns([triggered]);

        var result = await automation.AdvanceAsync(project.Id, "test", CancellationToken.None);

        Assert.Equal("intake", result);
        Assert.Equal("intake", project.Status);
        Assert.Equal("due", triggered.Status);
        Assert.NotNull(triggered.DueAt);
    }

    [Fact]
    public async Task Advance_MovesToDevelopmentOnlyWithApprovedIntakeAndFirstPayment()
    {
        var (automation, project, quotes, projects) = Create();
        project.Status = "intake";
        projects.FindIntakeByProjectAsync(project.Id, Arg.Any<CancellationToken>()).Returns(new ProjectIntake { Status = "approved" });
        var milestone = new PaymentMilestone { Status = "paid", SortOrder = 0 };
        quotes.GetMilestonesForUpdateAsync(project.Id, Arg.Any<CancellationToken>()).Returns([milestone]);

        var result = await automation.AdvanceAsync(project.Id, "test", CancellationToken.None);

        Assert.Equal("in_development", result);
        Assert.Equal("in_development", project.Status);
        Assert.NotNull(project.StartedAt);
    }

    [Fact]
    public async Task Advance_DoesNotMoveWithoutBothConditions()
    {
        var (automation, project, quotes, projects) = Create();
        project.Status = "intake";
        projects.FindIntakeByProjectAsync(project.Id, Arg.Any<CancellationToken>()).Returns(new ProjectIntake { Status = "submitted" });
        quotes.GetMilestonesForUpdateAsync(project.Id, Arg.Any<CancellationToken>())
            .Returns([new PaymentMilestone { Status = "paid", SortOrder = 0 }]);

        var result = await automation.AdvanceAsync(project.Id, "test", CancellationToken.None);

        Assert.Null(result);
        Assert.Equal("intake", project.Status);
    }

    [Fact]
    public async Task Advance_MovesToDeliveryWhenTheLastMilestoneIsPaid()
    {
        var (automation, project, quotes, _) = Create();
        project.Status = "first_review";
        quotes.GetMilestonesForUpdateAsync(project.Id, Arg.Any<CancellationToken>())
            .Returns([new PaymentMilestone { Status = "paid", SortOrder = 0 }, new PaymentMilestone { Status = "paid", SortOrder = 1 }]);

        var result = await automation.AdvanceAsync(project.Id, "test", CancellationToken.None);

        Assert.Equal("delivery", result);
        Assert.Equal("delivery", project.Status);
    }
}
