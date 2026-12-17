namespace GelyxLabs.Application.Features.GelyxAi;

using System.Text.Json;
using GelyxLabs.Application.Features.Catalog;
using GelyxLabs.Domain.Common;

/// <summary>Server-side context for a tool call; never built from model output.</summary>
public sealed record AiToolContext(Guid WorkspaceId, Guid ConversationId, Guid? UserId, string Channel);

public interface IAiTool
{
    string Key { get; }

    string Description { get; }

    string ParametersJsonSchema { get; }

    Task<Result<string>> ExecuteAsync(string argumentsJson, AiToolContext context, CancellationToken cancellationToken);
}

/// <summary>Closed allowlist of tools the model may invoke.</summary>
public interface IAiToolRegistry
{
    IReadOnlyList<AiToolDefinition> GetDefinitions(IReadOnlyCollection<string> enabledKeys);

    Task<Result<string>> ExecuteAsync(string toolKey, string argumentsJson, IReadOnlyCollection<string> enabledKeys, AiToolContext context, CancellationToken cancellationToken);
}

public sealed class AiToolRegistry(IEnumerable<IAiTool> tools) : IAiToolRegistry
{
    private readonly Dictionary<string, IAiTool> _tools = tools.ToDictionary(tool => tool.Key, StringComparer.Ordinal);

    public IReadOnlyList<AiToolDefinition> GetDefinitions(IReadOnlyCollection<string> enabledKeys) =>
        enabledKeys
            .Distinct(StringComparer.Ordinal)
            .Where(_tools.ContainsKey)
            .Select(key => new AiToolDefinition(_tools[key].Key, _tools[key].Description, _tools[key].ParametersJsonSchema))
            .ToArray();

    public async Task<Result<string>> ExecuteAsync(string toolKey, string argumentsJson, IReadOnlyCollection<string> enabledKeys, AiToolContext context, CancellationToken cancellationToken)
    {
        if (!enabledKeys.Contains(toolKey) || !_tools.TryGetValue(toolKey, out var tool))
            return Result.Failure<string>(GelyxAiError.ToolNotAllowed);
        return await tool.ExecuteAsync(argumentsJson, context, cancellationToken);
    }
}

/// <summary>Exposes the administrable catalog (packages, extras, support plans) with real prices.</summary>
public sealed class GetServiceCatalogTool(ICatalogRepository catalog) : IAiTool
{
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);

    public string Key => "get_service_catalog";

    public string Description =>
        "Returns the active GELYX Labs catalog: packages, extras and support plans with their prices in MXN before taxes. Use it whenever prices are needed; never invent them.";

    public string ParametersJsonSchema => """{"type":"object","properties":{},"additionalProperties":false}""";

    public async Task<Result<string>> ExecuteAsync(string argumentsJson, AiToolContext context, CancellationToken cancellationToken)
    {
        var items = await catalog.GetActiveAsync(cancellationToken);
        var payload = items.Select(item => new { kind = item.Kind, key = item.Key, name = item.Name, price = item.Price });
        return Result.Success(JsonSerializer.Serialize(payload, JsonOptions));
    }
}
