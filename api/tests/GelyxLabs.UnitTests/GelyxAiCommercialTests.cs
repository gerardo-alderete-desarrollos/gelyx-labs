using GelyxLabs.Application.Abstractions.Dispatching;
using GelyxLabs.Application.Features.Catalog;
using GelyxLabs.Application.Features.GelyxAi;
using GelyxLabs.Application.Features.Leads;
using GelyxLabs.Application.Features.Meetings;
using GelyxLabs.Application.Features.Notifications;
using GelyxLabs.Domain.Common;
using GelyxLabs.Domain.Entities;
using Microsoft.Extensions.Configuration;
using NSubstitute;
using Xunit;

namespace GelyxLabs.UnitTests;

public sealed class GelyxAiCommercialTests
{
    private static readonly AiToolContext Context = new(Guid.NewGuid(), Guid.NewGuid(), null, "web");

    private static ICatalogRepository Catalog()
    {
        var catalog = Substitute.For<ICatalogRepository>();
        catalog.GetActiveAsync(Arg.Any<CancellationToken>()).Returns([
            new CatalogItemDto(Guid.NewGuid(), "package", "landing", "Landing Express", 2990m, true, 10),
            new CatalogItemDto(Guid.NewGuid(), "package", "web", "Web Corporativa", 6990m, true, 20),
            new CatalogItemDto(Guid.NewGuid(), "package", "tienda", "Tienda en línea", 9990m, true, 30),
            new CatalogItemDto(Guid.NewGuid(), "extra", "logo", "Diseño de logo", 5000m, true, 90),
        ]);
        return catalog;
    }

    [Fact]
    public async Task RecommendService_RanksPackagesByTheNeed()
    {
        var result = await new RecommendServiceTool(Catalog())
            .ExecuteAsync("""{"need":"quiero una tienda para vender por internet"}""", Context, CancellationToken.None);

        Assert.True(result.IsSuccess);
        Assert.Contains("\"tienda\"", result.Value);
        Assert.Contains("9990", result.Value);
        Assert.DoesNotContain("logo", result.Value);
    }

    [Fact]
    public async Task RecommendService_RejectsMissingArguments()
    {
        var result = await new RecommendServiceTool(Catalog()).ExecuteAsync("{}", Context, CancellationToken.None);
        Assert.Equal("gelyx_ai_invalid_arguments", result.Error.Code);
    }

    [Fact]
    public async Task CreateLead_RequiresConsentBeforeRegistering()
    {
        var dispatcher = Substitute.For<IDispatcher>();
        var result = await new CreateLeadTool(dispatcher, Substitute.For<ICatalogRepository>(), Substitute.For<IGelyxAiRepository>())
            .ExecuteAsync("""{"name":"Ana","email":"ana@example.com","consent":false}""", Context, CancellationToken.None);

        Assert.Equal("lead_consent_required", result.Error.Code);
        await dispatcher.DidNotReceive().Send(Arg.Any<CreateLeadCommand>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task CreateLead_RejectsInvalidEmail()
    {
        var result = await new CreateLeadTool(Substitute.For<IDispatcher>(), Substitute.For<ICatalogRepository>(), Substitute.For<IGelyxAiRepository>())
            .ExecuteAsync("""{"name":"Ana","email":"not-an-email","consent":true}""", Context, CancellationToken.None);
        Assert.Equal("lead_invalid_email", result.Error.Code);
    }

    [Fact]
    public async Task CreateLead_RegistersTheProspectWithConsent()
    {
        var dispatcher = Substitute.For<IDispatcher>();
        dispatcher.Send(Arg.Any<CreateLeadCommand>(), Arg.Any<CancellationToken>())
            .Returns(Result.Success(new LeadDto(Guid.NewGuid(), "Ana", "ana@example.com", null, null, null, null,
                "Quiero una página", "new", null, DateTimeOffset.UtcNow, null, null, null, null, null, null,
                false, null, null, "gelyx-ai")));

        var catalog = Substitute.For<ICatalogRepository>();
        catalog.GetActiveAsync(Arg.Any<CancellationToken>()).Returns([
            new CatalogItemDto(Guid.NewGuid(), "package", "web", "Web Corporativa", 6990m, true, 10),
            new CatalogItemDto(Guid.NewGuid(), "extra", "seo", "SEO inicial", 1200m, true, 20),
        ]);
        var repository = Substitute.For<IGelyxAiRepository>();
        var conversation = new Conversation { WorkspaceId = Context.WorkspaceId };
        repository.FindConversationAsync(Context.ConversationId, Context.WorkspaceId, Arg.Any<CancellationToken>()).Returns(conversation);

        var result = await new CreateLeadTool(dispatcher, catalog, repository)
            .ExecuteAsync("""{"name":"Ana","email":"ana@example.com","message":"Quiero una página","packageKey":"web","extraKeys":["seo","desconocido"],"consent":true}""", Context, CancellationToken.None);

        Assert.True(result.IsSuccess);
        Assert.Contains("created", result.Value);
        await dispatcher.Received(1).Send(
            Arg.Is<CreateLeadCommand>(command => command.Email == "ana@example.com" && command.Source == "gelyx-ai" && command.PrivacyAccepted &&
                command.Quote != null && command.Quote.Subtotal == 8190m && command.Quote.Extras!.Count == 1 &&
                command.Budget != null && command.Budget.Contains("8,190")),
            Arg.Any<CancellationToken>());
        await repository.Received(1).SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task RequestHumanContact_MarksTheConversationAndNotifies()
    {
        var repository = Substitute.For<IGelyxAiRepository>();
        var conversation = new Conversation { WorkspaceId = Context.WorkspaceId, Status = "active" };
        repository.FindConversationAsync(Context.ConversationId, Context.WorkspaceId, Arg.Any<CancellationToken>()).Returns(conversation);
        var notifications = Substitute.For<INotificationService>();

        var result = await new RequestHumanContactTool(repository, notifications)
            .ExecuteAsync("""{"reason":"requiere cotización especial"}""", Context, CancellationToken.None);

        Assert.True(result.IsSuccess);
        Assert.Equal("waiting_human", conversation.Status);
        await notifications.Received(1).NotifyAsync(
            Arg.Is<NotificationRequest>(request => request.Type == "ai.human_requested"),
            Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task GetBookingLink_RequiresARegisteredLead()
    {
        var repository = Substitute.For<IGelyxAiRepository>();
        repository.FindConversationAsync(Context.ConversationId, Context.WorkspaceId, Arg.Any<CancellationToken>())
            .Returns(new Conversation { WorkspaceId = Context.WorkspaceId });

        var tool = new GetBookingLinkTool(repository, Substitute.For<ILeadsRepository>(),
            Substitute.For<IMeetingsRepository>(), new ConfigurationBuilder().Build());
        var result = await tool.ExecuteAsync("{}", Context, CancellationToken.None);

        Assert.True(result.IsSuccess);
        Assert.Contains("create_lead", result.Value);
        Assert.DoesNotContain("/agendar/", result.Value);
    }

    [Fact]
    public async Task GetBookingLink_ReturnsTheExactSchedulingUrl()
    {
        var leadId = Guid.NewGuid();
        var repository = Substitute.For<IGelyxAiRepository>();
        repository.FindConversationAsync(Context.ConversationId, Context.WorkspaceId, Arg.Any<CancellationToken>())
            .Returns(new Conversation { WorkspaceId = Context.WorkspaceId, LeadId = leadId });
        var meetings = Substitute.For<IMeetingsRepository>();
        meetings.FindOpenInvitationAsync(leadId, "discovery", Arg.Any<DateTimeOffset>(), Arg.Any<CancellationToken>())
            .Returns(new MeetingInvitation { LeadId = leadId, MeetingTypeKey = "discovery", Token = "tok-ai" });
        var configuration = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?> { ["Web:PublicBaseUrl"] = "https://gelyxs-labs.vercel.app" })
            .Build();

        var tool = new GetBookingLinkTool(repository, Substitute.For<ILeadsRepository>(), meetings, configuration);
        var result = await tool.ExecuteAsync("{}", Context, CancellationToken.None);

        Assert.True(result.IsSuccess);
        Assert.Contains("https://gelyxs-labs.vercel.app/agendar/tok-ai", result.Value);
    }

    [Fact]
    public async Task StartPublicChat_PassesTheVisitorLanguageHint()
    {
        var (repository, workspace, orchestrator) = Setup();
        AgentRunRequest? captured = null;
        orchestrator.RunStreamAsync(Arg.Do<AgentRunRequest>(request => captured = request), Arg.Any<CancellationToken>())
            .Returns(EmptyStream());

        await new StartPublicChatHandler(repository, workspace, orchestrator)
            .Handle(new StartPublicChatCommand(null, "Hello", "en"), CancellationToken.None);

        Assert.NotNull(captured);
        Assert.Contains("English", captured!.SystemHint);
    }

    [Fact]
    public async Task StartPublicChat_CreatesAConversationWithAnUnguessableToken()
    {
        var (repository, workspace, orchestrator) = Setup();
        var handler = new StartPublicChatHandler(repository, workspace, orchestrator);

        var result = await handler.Handle(new StartPublicChatCommand(null, "Hola"), CancellationToken.None);

        Assert.True(result.IsSuccess);
        Assert.True(result.Value!.Token.Length >= 32);
        await repository.Received(1).AddConversationAsync(
            Arg.Is<Conversation>(conversation => conversation.Channel == "web" && conversation.PublicToken == result.Value.Token),
            Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task StartPublicChat_ContinuesTheConversationByToken()
    {
        var (repository, workspace, orchestrator) = Setup();
        var existing = new Conversation { WorkspaceId = WorkspaceId, PublicToken = "existing-token", Channel = "web" };
        repository.FindConversationByPublicTokenAsync("existing-token", Arg.Any<CancellationToken>()).Returns(existing);

        var result = await new StartPublicChatHandler(repository, workspace, orchestrator)
            .Handle(new StartPublicChatCommand("existing-token", "Sigo aquí"), CancellationToken.None);

        Assert.True(result.IsSuccess);
        Assert.Equal("existing-token", result.Value!.Token);
        await repository.DidNotReceive().AddConversationAsync(Arg.Any<Conversation>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task StartPublicChat_IgnoresTokensFromAnotherWorkspace()
    {
        var (repository, workspace, orchestrator) = Setup();
        repository.FindConversationByPublicTokenAsync("foreign-token", Arg.Any<CancellationToken>())
            .Returns(new Conversation { WorkspaceId = Guid.NewGuid(), PublicToken = "foreign-token" });

        var result = await new StartPublicChatHandler(repository, workspace, orchestrator)
            .Handle(new StartPublicChatCommand("foreign-token", "Hola"), CancellationToken.None);

        Assert.True(result.IsSuccess);
        Assert.NotEqual("foreign-token", result.Value!.Token);
        await repository.Received(1).AddConversationAsync(Arg.Any<Conversation>(), Arg.Any<CancellationToken>());
    }

    private static readonly Guid WorkspaceId = Guid.NewGuid();

    private static (IGelyxAiRepository Repository, IWorkspaceContext Workspace, IAgentOrchestrator Orchestrator) Setup()
    {
        var repository = Substitute.For<IGelyxAiRepository>();
        var workspace = Substitute.For<IWorkspaceContext>();
        var orchestrator = Substitute.For<IAgentOrchestrator>();
        workspace.GetWorkspaceIdAsync(Arg.Any<CancellationToken>()).Returns(WorkspaceId);
        repository.FindAgentAsync(WorkspaceId, GelyxAiAgentKeys.Commercial, Arg.Any<CancellationToken>())
            .Returns(new AgentConfig { WorkspaceId = WorkspaceId, Key = GelyxAiAgentKeys.Commercial, SystemPrompt = "prompt" });
        orchestrator.RunStreamAsync(Arg.Any<AgentRunRequest>(), Arg.Any<CancellationToken>())
            .Returns(EmptyStream());
        return (repository, workspace, orchestrator);
    }

    private static async IAsyncEnumerable<AgentStreamEvent> EmptyStream()
    {
        await Task.CompletedTask;
        yield return new AgentStreamEvent.Completed(new AgentReplyDto(Guid.NewGuid(), "Hola", []));
    }

    [Fact]
    public async Task OrchestratorStream_ForwardsProviderDeltas()
    {
        var repository = Substitute.For<IGelyxAiRepository>();
        var provider = Substitute.For<IAIProvider>();
        var tools = Substitute.For<IAiToolRegistry>();
        provider.Name.Returns("test");
        var agent = new AgentConfig { WorkspaceId = Guid.NewGuid(), Key = GelyxAiAgentKeys.Commercial, SystemPrompt = "prompt", MaxToolIterations = 2 };
        var conversation = new Conversation { WorkspaceId = agent.WorkspaceId, AgentConfigId = agent.Id };
        repository.FindAgentAsync(agent.WorkspaceId, agent.Key, Arg.Any<CancellationToken>()).Returns(agent);
        repository.FindConversationAsync(conversation.Id, agent.WorkspaceId, Arg.Any<CancellationToken>()).Returns(conversation);
        repository.GetMessagesAsync(conversation.Id, Arg.Any<int>(), Arg.Any<CancellationToken>()).Returns([]);
        repository.GetEnabledToolKeysAsync(agent.Id, Arg.Any<CancellationToken>()).Returns([]);
        repository.GetToolLimitsAsync(agent.Id, Arg.Any<CancellationToken>()).Returns(new Dictionary<string, int>());
        provider.StreamAsync(Arg.Any<AiRequest>(), Arg.Any<CancellationToken>()).Returns(Deltas());

        var events = new List<AgentStreamEvent>();
        await foreach (var streamEvent in new AgentOrchestrator(repository, provider, tools)
            .RunStreamAsync(new AgentRunRequest(agent.WorkspaceId, agent.Key, conversation.Id, "Hola", null), CancellationToken.None))
        {
            events.Add(streamEvent);
        }

        Assert.Equal(["Hola", " mundo"], events.OfType<AgentStreamEvent.Delta>().Select(delta => delta.Text));
        Assert.Single(events.OfType<AgentStreamEvent.Completed>());
    }

    private static async IAsyncEnumerable<AiStreamEvent> Deltas()
    {
        await Task.CompletedTask;
        yield return new AiStreamEvent.TextDelta("Hola");
        yield return new AiStreamEvent.TextDelta(" mundo");
        yield return new AiStreamEvent.Completed(new AiResponse("Hola mundo", [], new AiUsage(3, 2)));
    }
}
