using GelyxLabs.Application.Abstractions.Audit;
using GelyxLabs.Application.Features.Dashboard;
using GelyxLabs.Application.Features.GelyxAi;
using GelyxLabs.Application.Features.Leads;
using GelyxLabs.Domain.Common;
using GelyxLabs.Domain.Entities;
using NSubstitute;
using Xunit;

namespace GelyxLabs.UnitTests;

public sealed class GelyxAiAdminToolsTests
{
    private static readonly AiToolContext Context = new(
        Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid(), "admin",
        new HashSet<string> { "leads.read", "gelyx-ai.read", "gelyx-ai.use", "dashboard.access" });

    private static LeadDto Lead() => new(
        Guid.NewGuid(), "Ana Pérez", "ana@example.com", "555", "Acme", null, null,
        "Quiero una tienda", "contacted", "Llamar el lunes", DateTimeOffset.UtcNow, null, null,
        null, "ecommerce", "1 mes", "email", false, null, null, "landing", QuoteTotal: 9990m);

    [Fact]
    public async Task SearchLeads_ReturnsShortList()
    {
        var leads = Substitute.For<ILeadsRepository>();
        var lead = Lead();
        leads.GetLeadsAsync(null, "ana", 1, 10, Arg.Any<CancellationToken>())
            .Returns(new GelyxLabs.Application.PagedResult<LeadDto>([lead], 1, 1, 10));

        var result = await new SearchLeadsTool(leads).ExecuteAsync("""{"search":"ana"}""", Context, CancellationToken.None);

        Assert.True(result.IsSuccess);
        Assert.Contains("ana@example.com", result.Value);
        Assert.Contains(lead.Id.ToString(), result.Value);
    }

    [Fact]
    public async Task GetLeadDetails_ReturnsFullLead()
    {
        var leads = Substitute.For<ILeadsRepository>();
        var lead = Lead();
        leads.GetLeadAsync(lead.Id, Arg.Any<CancellationToken>()).Returns(lead);

        var result = await new GetLeadDetailsTool(leads).ExecuteAsync($$"""{"leadId":"{{lead.Id}}"}""", Context, CancellationToken.None);

        Assert.True(result.IsSuccess);
        Assert.Contains("Llamar el lunes", result.Value);
        Assert.Contains("9990", result.Value);
    }

    [Fact]
    public async Task SummarizeConversation_ReturnsTranscriptForAGivenLead()
    {
        var repository = Substitute.For<IGelyxAiRepository>();
        var conversation = new Conversation { WorkspaceId = Context.WorkspaceId, Channel = "web", Status = "active" };
        repository.FindLatestConversationByLeadAsync(Context.WorkspaceId, Arg.Any<Guid>(), Arg.Any<CancellationToken>()).Returns(conversation);
        repository.GetMessagesAsync(conversation.Id, Arg.Any<int>(), Arg.Any<CancellationToken>()).Returns([
            new Message { ConversationId = conversation.Id, Role = "user", Content = "Quiero una web" },
            new Message { ConversationId = conversation.Id, Role = "assistant", Content = "Claro, te ayudo" }
        ]);
        var leadId = Guid.NewGuid();

        var result = await new SummarizeConversationTool(repository).ExecuteAsync($$"""{"leadId":"{{leadId}}"}""", Context, CancellationToken.None);

        Assert.True(result.IsSuccess);
        Assert.Contains("Quiero una web", result.Value);
        Assert.Contains("Claro, te ayudo", result.Value);
    }

    [Fact]
    public async Task GetPendingFollowUps_ListsOpenTasks()
    {
        var repository = Substitute.For<IGelyxAiRepository>();
        repository.GetFollowUpTasksAsync(Context.WorkspaceId, "open", Arg.Any<CancellationToken>())
            .Returns([new FollowUpTask { WorkspaceId = Context.WorkspaceId, Title = "Llamar a Ana" }]);

        var result = await new GetPendingFollowUpsTool(repository).ExecuteAsync("{}", Context, CancellationToken.None);

        Assert.True(result.IsSuccess);
        Assert.Contains("Llamar a Ana", result.Value);
    }

    [Fact]
    public async Task CreateFollowUpTask_RequiresHumanConfirmation()
    {
        var repository = Substitute.For<IGelyxAiRepository>();
        var audit = Substitute.For<IAuditLogger>();

        var denied = await new CreateFollowUpTaskTool(repository, audit)
            .ExecuteAsync("""{"title":"Llamar","confirmed":false}""", Context, CancellationToken.None);

        Assert.Equal("human_confirmation_required", denied.Error.Code);
        await repository.DidNotReceive().AddFollowUpTaskAsync(Arg.Any<FollowUpTask>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task CreateFollowUpTask_CreatesAndAuditsWhenConfirmed()
    {
        var repository = Substitute.For<IGelyxAiRepository>();
        var audit = Substitute.For<IAuditLogger>();

        var result = await new CreateFollowUpTaskTool(repository, audit)
            .ExecuteAsync("""{"title":"Llamar a Ana","confirmed":true}""", Context, CancellationToken.None);

        Assert.True(result.IsSuccess);
        await repository.Received(1).AddFollowUpTaskAsync(
            Arg.Is<FollowUpTask>(task => task.Title == "Llamar a Ana" && task.WorkspaceId == Context.WorkspaceId && task.CreatedByUserId == Context.UserId),
            Arg.Any<CancellationToken>());
        await audit.Received(1).LogAsync("gelyx_ai.followup_created", "follow_up_task", Arg.Any<string>(), Arg.Any<Dictionary<string, object?>>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task DraftFollowUpEmail_BuildsADraftAndNeverSends()
    {
        var leads = Substitute.For<ILeadsRepository>();
        var lead = Lead();
        leads.GetLeadAsync(lead.Id, Arg.Any<CancellationToken>()).Returns(lead);

        var result = await new DraftFollowUpEmailTool(leads).ExecuteAsync($$"""{"leadId":"{{lead.Id}}","purpose":"Retomar la propuesta enviada"}""", Context, CancellationToken.None);

        Assert.True(result.IsSuccess);
        Assert.Contains("Retomar la propuesta enviada", result.Value);
        Assert.Contains("\"sent\":false", result.Value.Replace(" ", ""));
        Assert.Contains("ana@example.com", result.Value);
    }

    [Fact]
    public async Task GetSalesMetrics_ReturnsDashboardNumbers()
    {
        var metrics = Substitute.For<IDashboardMetricsRepository>();
        metrics.GetMetricsAsync(Arg.Any<DateTimeOffset>(), Arg.Any<CancellationToken>())
            .Returns(new DashboardMetricsDto(3, 2, 1, 4, 5, 5000m, 1, 2, CollectedTotal: 2500m, PendingTotal: 1500m));

        var result = await new GetSalesMetricsTool(metrics).ExecuteAsync("{}", Context, CancellationToken.None);

        Assert.True(result.IsSuccess);
        Assert.Contains("2500", result.Value);
        Assert.Contains("\"activeProjects\":4", result.Value.Replace(" ", ""));
    }

    private sealed class RestrictedTool : IAiTool
    {
        public string Key => "restricted";
        public string Description => "restricted tool";
        public string ParametersJsonSchema => """{"type":"object"}""";
        public string? RequiredPermission => "leads.read";
        public Task<Result<string>> ExecuteAsync(string argumentsJson, AiToolContext context, CancellationToken cancellationToken) =>
            Task.FromResult(Result.Success("ok"));
    }

    [Fact]
    public async Task ToolRegistry_EnforcesTheActorPermission()
    {
        var registry = new AiToolRegistry([new RestrictedTool()]);
        var withoutPermission = new AiToolContext(Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid(), "admin", new HashSet<string>());
        var withPermission = withoutPermission with { Permissions = new HashSet<string> { "leads.read" } };

        var denied = await registry.ExecuteAsync("restricted", "{}", ["restricted"], withoutPermission, CancellationToken.None);
        var allowed = await registry.ExecuteAsync("restricted", "{}", ["restricted"], withPermission, CancellationToken.None);

        Assert.Equal("forbidden", denied.Error.Code);
        Assert.True(allowed.IsSuccess);
    }
}
