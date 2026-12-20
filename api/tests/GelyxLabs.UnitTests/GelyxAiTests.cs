using GelyxLabs.Application.Features.Catalog;
using GelyxLabs.Application.Features.GelyxAi;
using GelyxLabs.Domain.Common;
using GelyxLabs.Domain.Entities;
using NSubstitute;
using Xunit;

namespace GelyxLabs.UnitTests;

public sealed class GelyxAiTests
{
    private static (IGelyxAiRepository Repository, IAIProvider Provider, IAiToolRegistry Tools, AgentConfig Agent, Conversation Conversation) Setup(int maxIterations = 3)
    {
        var repository = Substitute.For<IGelyxAiRepository>();
        var provider = Substitute.For<IAIProvider>();
        var tools = Substitute.For<IAiToolRegistry>();
        provider.Name.Returns("test-provider");
        var agent = new AgentConfig { WorkspaceId = Guid.NewGuid(), Key = GelyxAiAgentKeys.Commercial, SystemPrompt = "prompt", MaxToolIterations = maxIterations };
        var conversation = new Conversation { WorkspaceId = agent.WorkspaceId, AgentConfigId = agent.Id };
        repository.FindAgentAsync(agent.WorkspaceId, agent.Key, Arg.Any<CancellationToken>()).Returns(agent);
        repository.FindConversationAsync(conversation.Id, agent.WorkspaceId, Arg.Any<CancellationToken>()).Returns(conversation);
        repository.GetMessagesAsync(conversation.Id, Arg.Any<int>(), Arg.Any<CancellationToken>()).Returns([]);
        repository.GetEnabledToolKeysAsync(agent.Id, Arg.Any<CancellationToken>()).Returns(["get_service_catalog"]);
        repository.GetToolLimitsAsync(agent.Id, Arg.Any<CancellationToken>()).Returns(new Dictionary<string, int> { ["get_service_catalog"] = 10 });
        repository.GetConfirmationRequiredToolsAsync(agent.Id, Arg.Any<CancellationToken>()).Returns(new HashSet<string>());
        tools.GetDefinitions(Arg.Any<IReadOnlyCollection<string>>()).Returns([new AiToolDefinition("get_service_catalog", "desc", "{}")]);
        return (repository, provider, tools, agent, conversation);
    }

    [Fact]
    public async Task Orchestrator_ReturnsReplyAndPersistsMessagesAndUsage()
    {
        var (repository, provider, tools, agent, conversation) = Setup();
        provider.CompleteAsync(Arg.Any<AiRequest>(), Arg.Any<CancellationToken>())
            .Returns(Result.Success(new AiResponse("Hola, ¿en qué te ayudo?", [], new AiUsage(10, 5))));

        var result = await new AgentOrchestrator(repository, provider, tools)
            .RunAsync(new AgentRunRequest(agent.WorkspaceId, agent.Key, conversation.Id, "Hola", null), CancellationToken.None);

        Assert.True(result.IsSuccess);
        Assert.Equal("Hola, ¿en qué te ayudo?", result.Value!.Reply);
        Assert.Empty(result.Value.ToolsUsed);
        await repository.Received(1).AddMessageAsync(Arg.Is<Message>(m => m.Role == "user" && m.Content == "Hola"), Arg.Any<CancellationToken>());
        await repository.Received(1).AddMessageAsync(Arg.Is<Message>(m => m.Role == "assistant" && m.Content == "Hola, ¿en qué te ayudo?"), Arg.Any<CancellationToken>());
        await repository.Received(1).AddUsageAsync(Arg.Is<AiUsageRecord>(u => u.InputTokens == 10 && u.OutputTokens == 5 && u.Provider == "test-provider"), Arg.Any<CancellationToken>());
        await repository.Received(1).SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Orchestrator_ExecutesToolsAndContinuesTheLoop()
    {
        var (repository, provider, tools, agent, conversation) = Setup();
        var call = new AiToolCall("call-1", "get_service_catalog", "{}");
        provider.CompleteAsync(Arg.Any<AiRequest>(), Arg.Any<CancellationToken>())
            .Returns(
                Result.Success(new AiResponse(null, [call], new AiUsage(10, 2))),
                Result.Success(new AiResponse("El paquete cuesta $6,990.", [], new AiUsage(20, 8))));
        tools.ExecuteAsync("get_service_catalog", "{}", Arg.Any<IReadOnlyCollection<string>>(), Arg.Any<AiToolContext>(), Arg.Any<CancellationToken>())
            .Returns(Result.Success("[{\"name\":\"Web Corporativa\",\"price\":6990}]"));

        var result = await new AgentOrchestrator(repository, provider, tools)
            .RunAsync(new AgentRunRequest(agent.WorkspaceId, agent.Key, conversation.Id, "¿Cuánto cuesta?", null), CancellationToken.None);

        Assert.True(result.IsSuccess);
        Assert.Equal("El paquete cuesta $6,990.", result.Value!.Reply);
        Assert.Equal(["get_service_catalog"], result.Value.ToolsUsed);
        await repository.Received(1).AddToolExecutionAsync(
            Arg.Is<ToolExecution>(execution => execution.ToolKey == "get_service_catalog" && execution.Status == "success"),
            Arg.Any<CancellationToken>());
        await provider.Received(2).CompleteAsync(Arg.Any<AiRequest>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Orchestrator_StopsAtTheToolLoopLimit()
    {
        var (repository, provider, tools, agent, conversation) = Setup(maxIterations: 2);
        provider.CompleteAsync(Arg.Any<AiRequest>(), Arg.Any<CancellationToken>())
            .Returns(Result.Success(new AiResponse(null, [new AiToolCall("call-1", "get_service_catalog", "{}")], AiUsage.Empty)));
        tools.ExecuteAsync(Arg.Any<string>(), Arg.Any<string>(), Arg.Any<IReadOnlyCollection<string>>(), Arg.Any<AiToolContext>(), Arg.Any<CancellationToken>())
            .Returns(Result.Success("{}"));

        var result = await new AgentOrchestrator(repository, provider, tools)
            .RunAsync(new AgentRunRequest(agent.WorkspaceId, agent.Key, conversation.Id, "Loop", null), CancellationToken.None);

        Assert.True(result.IsFailure);
        Assert.Equal("gelyx_ai_tool_loop_limit", result.Error.Code);
        await provider.Received(2).CompleteAsync(Arg.Any<AiRequest>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Orchestrator_FailsWhenTheProviderFails()
    {
        var (repository, provider, tools, agent, conversation) = Setup();
        provider.CompleteAsync(Arg.Any<AiRequest>(), Arg.Any<CancellationToken>())
            .Returns(Result.Failure<AiResponse>(AiProviderError.RequestFailed));

        var result = await new AgentOrchestrator(repository, provider, tools)
            .RunAsync(new AgentRunRequest(agent.WorkspaceId, agent.Key, conversation.Id, "Hola", null), CancellationToken.None);

        Assert.True(result.IsFailure);
        Assert.Equal("ai_provider_request_failed", result.Error.Code);
    }

    [Fact]
    public async Task Orchestrator_DeniesWriteToolsWithoutHumanConfirmation()
    {
        var (repository, provider, tools, agent, conversation) = Setup();
        repository.GetConfirmationRequiredToolsAsync(agent.Id, Arg.Any<CancellationToken>()).Returns(new HashSet<string> { "get_service_catalog" });
        provider.CompleteAsync(Arg.Any<AiRequest>(), Arg.Any<CancellationToken>())
            .Returns(
                Result.Success(new AiResponse(null, [new AiToolCall("call-1", "get_service_catalog", "{}")], AiUsage.Empty)),
                Result.Success(new AiResponse("Necesito tu confirmación para continuar.", [], AiUsage.Empty)));

        var result = await new AgentOrchestrator(repository, provider, tools)
            .RunAsync(new AgentRunRequest(agent.WorkspaceId, agent.Key, conversation.Id, "Crea la tarea", null, AllowWriteActions: false), CancellationToken.None);

        Assert.True(result.IsSuccess);
        Assert.Empty(result.Value!.ToolsUsed);
        var pending = Assert.Single(result.Value.PendingActions!);
        Assert.Equal("get_service_catalog", pending.ToolKey);
        await tools.DidNotReceive().ExecuteAsync(Arg.Any<string>(), Arg.Any<string>(), Arg.Any<IReadOnlyCollection<string>>(), Arg.Any<AiToolContext>(), Arg.Any<CancellationToken>());
        await repository.Received(1).AddToolExecutionAsync(
            Arg.Is<ToolExecution>(execution => execution.Status == "pending_confirmation" && execution.ErrorCode == "human_confirmation_required"),
            Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Orchestrator_AppendsTheSystemHint()
    {
        var (repository, provider, tools, agent, conversation) = Setup();
        provider.CompleteAsync(Arg.Any<AiRequest>(), Arg.Any<CancellationToken>())
            .Returns(Result.Success(new AiResponse("ok", [], AiUsage.Empty)));

        await new AgentOrchestrator(repository, provider, tools).RunAsync(
            new AgentRunRequest(agent.WorkspaceId, agent.Key, conversation.Id, "Hello", null, SystemHint: "Reply in English."),
            CancellationToken.None);

        await provider.Received(1).CompleteAsync(
            Arg.Is<AiRequest>(request => request.SystemPrompt != null && request.SystemPrompt.Contains("prompt") && request.SystemPrompt.Contains("Reply in English.")),
            Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Orchestrator_ExecutesConfirmedPendingActions()
    {
        var (repository, provider, tools, agent, conversation) = Setup();
        var pending = new ToolExecution
        {
            ConversationId = conversation.Id,
            ToolKey = "get_service_catalog",
            ArgumentsJson = "{}",
            Status = "pending_confirmation"
        };
        repository.FindToolExecutionAsync(pending.Id, Arg.Any<CancellationToken>()).Returns(pending);
        tools.ExecuteAsync("get_service_catalog", "{}", Arg.Any<IReadOnlyCollection<string>>(), Arg.Any<AiToolContext>(), Arg.Any<CancellationToken>())
            .Returns(Result.Success("{\"status\":\"created\"}"));
        provider.CompleteAsync(Arg.Any<AiRequest>(), Arg.Any<CancellationToken>())
            .Returns(Result.Success(new AiResponse("Tarea creada.", [], AiUsage.Empty)));

        var result = await new AgentOrchestrator(repository, provider, tools)
            .RunAsync(new AgentRunRequest(agent.WorkspaceId, agent.Key, conversation.Id,
                "Confirmo la acción pendiente.", null, ConfirmedExecutionIds: [pending.Id]), CancellationToken.None);

        Assert.True(result.IsSuccess);
        Assert.Equal("success", pending.Status);
        Assert.Contains("created", pending.ResultJson);
        await provider.Received(1).CompleteAsync(
            Arg.Is<AiRequest>(request => request.Messages.Any(message => message.Content.Contains("Acción confirmada"))),
            Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Orchestrator_RunsWriteToolsWhenTheUserAllowsIt()
    {
        var (repository, provider, tools, agent, conversation) = Setup();
        repository.GetConfirmationRequiredToolsAsync(agent.Id, Arg.Any<CancellationToken>()).Returns(new HashSet<string> { "get_service_catalog" });
        provider.CompleteAsync(Arg.Any<AiRequest>(), Arg.Any<CancellationToken>())
            .Returns(
                Result.Success(new AiResponse(null, [new AiToolCall("call-1", "get_service_catalog", "{}")], AiUsage.Empty)),
                Result.Success(new AiResponse("Tarea creada.", [], AiUsage.Empty)));
        tools.ExecuteAsync("get_service_catalog", "{}", Arg.Any<IReadOnlyCollection<string>>(), Arg.Any<AiToolContext>(), Arg.Any<CancellationToken>())
            .Returns(Result.Success("{\"status\":\"created\"}"));

        var result = await new AgentOrchestrator(repository, provider, tools)
            .RunAsync(new AgentRunRequest(agent.WorkspaceId, agent.Key, conversation.Id, "Crea la tarea", null, AllowWriteActions: true), CancellationToken.None);

        Assert.True(result.IsSuccess);
        Assert.Equal(["get_service_catalog"], result.Value!.ToolsUsed);
        await tools.Received(1).ExecuteAsync("get_service_catalog", "{}", Arg.Any<IReadOnlyCollection<string>>(), Arg.Any<AiToolContext>(), Arg.Any<CancellationToken>());
    }

    private sealed class CatalogTool : IAiTool
    {
        public string Key => "test_tool";
        public string Description => "test tool";
        public string ParametersJsonSchema => """{"type":"object"}""";
        public Task<Result<string>> ExecuteAsync(string argumentsJson, AiToolContext context, CancellationToken cancellationToken) =>
            Task.FromResult(Result.Success("executed"));
    }

    [Fact]
    public async Task ToolRegistry_OnlyExecutesEnabledTools()
    {
        var registry = new AiToolRegistry([new CatalogTool()]);
        var context = new AiToolContext(Guid.NewGuid(), Guid.NewGuid(), null, "admin");

        var allowed = await registry.ExecuteAsync("test_tool", "{}", ["test_tool"], context, CancellationToken.None);
        var denied = await registry.ExecuteAsync("test_tool", "{}", [], context, CancellationToken.None);
        var unknown = await registry.ExecuteAsync("not_a_tool", "{}", ["not_a_tool"], context, CancellationToken.None);

        Assert.True(allowed.IsSuccess);
        Assert.Equal("gelyx_ai_tool_not_allowed", denied.Error.Code);
        Assert.Equal("gelyx_ai_tool_not_allowed", unknown.Error.Code);
        Assert.Single(registry.GetDefinitions(["test_tool", "missing_tool"]));
    }

    [Fact]
    public async Task ServiceCatalogTool_ReturnsTheAdministrableCatalog()
    {
        var catalog = Substitute.For<ICatalogRepository>();
        catalog.GetActiveAsync(Arg.Any<CancellationToken>()).Returns([
            new CatalogItemDto(Guid.NewGuid(), "package", "web", "Web Corporativa", 6990m, true, 10),
            new CatalogItemDto(Guid.NewGuid(), "extra", "ai-agents", "Integración de agentes de IA", 4900m, true, 100),
        ]);

        var result = await new GetServiceCatalogTool(catalog).ExecuteAsync("{}", new AiToolContext(Guid.NewGuid(), Guid.NewGuid(), null, "admin"), CancellationToken.None);

        Assert.True(result.IsSuccess);
        Assert.Contains("Web Corporativa", result.Value);
        Assert.Contains("6990", result.Value);
        Assert.Contains("ai-agents", result.Value);
        Assert.Contains("4900", result.Value);
    }

    [Fact]
    public void KnowledgeChunker_SplitsLongContentIntoBoundedChunks()
    {
        var paragraph = new string('a', 400);
        var content = string.Join("\n\n", Enumerable.Repeat(paragraph, 10));
        var chunks = KnowledgeChunker.Split(content, maxChars: 1000);

        Assert.True(chunks.Count > 1);
        Assert.All(chunks, chunk => Assert.True(chunk.Length <= 1000));
        Assert.Equal(content.Replace("\n\n", ""), string.Concat(chunks).Replace("\n\n", ""));
    }
}
