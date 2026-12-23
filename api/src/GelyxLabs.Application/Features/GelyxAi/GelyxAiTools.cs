namespace GelyxLabs.Application.Features.GelyxAi;

using System.Globalization;
using System.Text.Json;
using GelyxLabs.Application.Abstractions.Dispatching;
using GelyxLabs.Application.Features.Catalog;
using GelyxLabs.Application.Features.Leads;
using GelyxLabs.Application.Features.Meetings;
using GelyxLabs.Application.Features.Notifications;
using GelyxLabs.Domain.Common;
using GelyxLabs.Domain.Entities;
using Microsoft.Extensions.Configuration;

/// <summary>Server-side context for a tool call; never built from model output.</summary>
public sealed record AiToolContext(Guid WorkspaceId, Guid ConversationId, Guid? UserId, string Channel, IReadOnlySet<string>? Permissions = null, bool AllowWriteActions = false);

public interface IAiTool
{
    string Key { get; }

    string Description { get; }

    string ParametersJsonSchema { get; }

    /// <summary>Permission the actor must hold; null means the tool only uses public data.</summary>
    string? RequiredPermission => null;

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
        // Permissions are validated on the server for the acting user, never granted by the model.
        if (tool.RequiredPermission is { } permission && !(context.Permissions?.Contains(permission) ?? false))
            return Result.Failure<string>(GelyxAiError.PermissionDenied);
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

/// <summary>Recommends packages from the administrable catalog based on the customer need.</summary>
public sealed class RecommendServiceTool(ICatalogRepository catalog) : IAiTool
{
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);
    private static readonly char[] Separators = [' ', ',', '.', ';', ':', '!', '?', '¡', '¿', '\n', '\t', '(', ')', '/'];

    public string Key => "recommend_service";

    public string Description =>
        "Recommends GELYX Labs packages for a customer need. Returns the best matching packages with their real prices from the catalog.";

    public string ParametersJsonSchema =>
        """{"type":"object","properties":{"need":{"type":"string","description":"What the customer needs, in their own words"}},"required":["need"],"additionalProperties":false}""";

    public async Task<Result<string>> ExecuteAsync(string argumentsJson, AiToolContext context, CancellationToken cancellationToken)
    {
        var need = AiToolArguments.GetString(argumentsJson, "need");
        if (string.IsNullOrWhiteSpace(need)) return Result.Failure<string>(GelyxAiError.InvalidArguments);

        var packages = (await catalog.GetActiveAsync(cancellationToken))
            .Where(item => item.Kind == CatalogKinds.Package)
            .ToArray();
        var words = need.ToLowerInvariant().Split(Separators, StringSplitOptions.RemoveEmptyEntries)
            .Where(word => word.Length > 2)
            .Distinct()
            .ToArray();
        var ranked = packages
            .Select(package => new
            {
                package,
                score = words.Count(word => package.Name.ToLowerInvariant().Contains(word, StringComparison.Ordinal))
            })
            .OrderByDescending(entry => entry.score)
            .ThenBy(entry => entry.package.Price)
            .Take(3)
            .Select(entry => new { key = entry.package.Key, name = entry.package.Name, price = entry.package.Price })
            .ToArray();
        return Result.Success(JsonSerializer.Serialize(new { need, recommendations = ranked }, JsonOptions));
    }
}

/// <summary>Registers a prospect through the existing leads module (requires explicit consent).</summary>
public sealed class CreateLeadTool(IDispatcher dispatcher, ICatalogRepository catalog, IGelyxAiRepository repository) : IAiTool
{
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);

    public string Key => "create_lead";

    public string Description =>
        "Registers the prospect's contact request, optionally with the package/extras the customer is interested in. Only call it after the customer explicitly agreed to be contacted (consent=true).";

    public string ParametersJsonSchema =>
        """{"type":"object","properties":{"name":{"type":"string"},"email":{"type":"string"},"phone":{"type":"string"},"company":{"type":"string"},"message":{"type":"string","description":"Summary of what the customer needs"},"projectType":{"type":"string"},"packageKey":{"type":"string","description":"Catalog package key the customer chose (from get_service_catalog)"},"extraKeys":{"type":"array","items":{"type":"string"},"description":"Catalog extra keys of interest"},"supportPlanKey":{"type":"string","description":"Catalog support plan key, if any"},"consent":{"type":"boolean","description":"True only when the customer explicitly accepted to be contacted and the privacy notice"}},"required":["name","email","consent"],"additionalProperties":false}""";

    public async Task<Result<string>> ExecuteAsync(string argumentsJson, AiToolContext context, CancellationToken cancellationToken)
    {
        var name = AiToolArguments.GetString(argumentsJson, "name")?.Trim();
        var email = AiToolArguments.GetString(argumentsJson, "email")?.Trim();
        if (string.IsNullOrWhiteSpace(name) || string.IsNullOrWhiteSpace(email))
            return Result.Failure<string>(GelyxAiError.InvalidArguments);
        if (!IsEmail(email)) return Result.Failure<string>(GelyxAiError.LeadInvalidEmail);
        if (!AiToolArguments.GetBoolean(argumentsJson, "consent"))
            return Result.Failure<string>(GelyxAiError.LeadConsentRequired);

        // Prices always come from the server catalog, never from the model.
        var active = await catalog.GetActiveAsync(cancellationToken);
        var package = active.FirstOrDefault(item => item.Kind == CatalogKinds.Package && item.Key == AiToolArguments.GetString(argumentsJson, "packageKey"));
        var extraKeys = AiToolArguments.GetStringArray(argumentsJson, "extraKeys");
        var extras = active.Where(item => item.Kind == CatalogKinds.Extra && extraKeys.Contains(item.Key))
            .Select(item => new QuoteItemDto(item.Key, item.Name, item.Price)).ToArray();
        var support = active.FirstOrDefault(item => item.Kind == CatalogKinds.Support && item.Key == AiToolArguments.GetString(argumentsJson, "supportPlanKey"));
        var subtotal = (package?.Price ?? 0) + extras.Sum(extra => extra.Price) + (support?.Price ?? 0);
        var quote = package is null && extras.Length == 0 && support is null
            ? null
            : new LeadQuoteDto(
                PackageId: package?.Key,
                PackageName: package?.Name,
                BasePrice: package?.Price ?? 0,
                Extras: extras,
                Scope: null,
                SupportPlanId: support?.Key,
                SupportPlanName: support?.Name,
                AnnualSupport: false,
                Subtotal: subtotal,
                Currency: "MXN",
                GeneratedAt: DateTimeOffset.UtcNow);

        var created = await dispatcher.Send(new CreateLeadCommand(
            Name: name,
            Email: email,
            Phone: AiToolArguments.GetString(argumentsJson, "phone"),
            Company: AiToolArguments.GetString(argumentsJson, "company"),
            Service: null,
            Budget: subtotal > 0 ? $"${subtotal.ToString("N0", CultureInfo.GetCultureInfo("es-MX"))} MXN (estimado)" : null,
            Message: AiToolArguments.GetString(argumentsJson, "message") ?? "Solicitud de contacto desde Gelyx AI",
            ProjectType: AiToolArguments.GetString(argumentsJson, "projectType"),
            Source: "gelyx-ai",
            Quote: quote,
            PrivacyAccepted: true), cancellationToken);
        if (created.IsFailure) return Result.Failure<string>(created.Error);

        // Link the conversation to the new lead so the team can read the chat from the lead.
        var conversation = await repository.FindConversationAsync(context.ConversationId, context.WorkspaceId, cancellationToken);
        if (conversation is not null)
        {
            conversation.LeadId = created.Value.Id;
            await repository.SaveChangesAsync(cancellationToken);
        }

        return Result.Success(JsonSerializer.Serialize(new { status = "created", leadId = created.Value.Id, estimatedSubtotal = subtotal }, JsonOptions));
    }

    private static bool IsEmail(string email) =>
        email.Length <= 256 && email.Contains('@') && email.Split('@') is [var local, var domain] &&
        local.Length > 0 && domain.Contains('.') && !domain.StartsWith('.') && !domain.EndsWith('.');
}

/// <summary>Hands the conversation over to a human and notifies the team.</summary>
public sealed class RequestHumanContactTool(IGelyxAiRepository repository, INotificationService notifications) : IAiTool
{
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);

    public string Key => "request_human_contact";

    public string Description =>
        "Transfers the conversation to the GELYX Labs team when the request cannot be solved by the agent.";

    public string ParametersJsonSchema =>
        """{"type":"object","properties":{"reason":{"type":"string","description":"Why a human is needed"}},"additionalProperties":false}""";

    public async Task<Result<string>> ExecuteAsync(string argumentsJson, AiToolContext context, CancellationToken cancellationToken)
    {
        var conversation = await repository.FindConversationAsync(context.ConversationId, context.WorkspaceId, cancellationToken);
        if (conversation is null) return Result.Failure<string>(GelyxAiError.ConversationNotFound);
        var reason = AiToolArguments.GetString(argumentsJson, "reason");
        conversation.Status = "waiting_human";
        await repository.SaveChangesAsync(cancellationToken);
        await notifications.NotifyAsync(new NotificationRequest(
            "ai.human_requested",
            new Dictionary<string, object?> { ["reason"] = reason ?? "-", ["conversationId"] = conversation.Id.ToString() },
            "/dashboard/gelyx-ai",
            "gelyx-ai.read"), cancellationToken);
        return Result.Success(JsonSerializer.Serialize(new { status = "waiting_human" }, JsonOptions));
    }
}

/// <summary>Returns the official scheduling URL for the current conversation's registered lead.</summary>
public sealed class GetBookingLinkTool(
    IGelyxAiRepository repository,
    ILeadsRepository leads,
    IMeetingsRepository meetings,
    IConfiguration configuration) : IAiTool
{
    public string Key => "get_booking_link";

    public string Description =>
        "Returns the official GELYX Labs meeting scheduling URL for this conversation's registered lead. Call it whenever the customer asks to book, schedule a meeting, or asks where they can book. If there is no registered lead yet, it tells you to ask for consent and register the lead first.";

    public string ParametersJsonSchema => """{"type":"object","properties":{},"additionalProperties":false}""";

    public async Task<Result<string>> ExecuteAsync(string argumentsJson, AiToolContext context, CancellationToken cancellationToken)
    {
        var conversation = await repository.FindConversationAsync(context.ConversationId, context.WorkspaceId, cancellationToken);
        var leadId = conversation?.LeadId;
        if (leadId is null)
        {
            return Result.Success(
                "Aún no hay un prospecto registrado para esta conversación. Pide consentimiento explícito y los datos de contacto, regístralos con create_lead y después llama a get_booking_link para compartir el enlace de agendado.");
        }

        var bookingUrl = await LeadBookingLinks.EnsureAsync(leads, meetings, leadId.Value, configuration, cancellationToken);
        if (bookingUrl is null)
            return Result.Success("No se pudo generar un enlace de agendado en este momento. Informa al cliente que el equipo de GELYX Labs se pondrá en contacto para coordinar la reunión.");

        return Result.Success(
            $"Enlace oficial de agendado: {bookingUrl}\nComparte esta URL exacta con el cliente para que elija día y hora. No la modifiques ni inventes otra URL.");
    }
}

/// <summary>Small, defensive JSON helpers for tool arguments.</summary>
public static class AiToolArguments
{
    public static string? GetString(string argumentsJson, string property)
    {
        var root = Parse(argumentsJson);
        return root is { } element && element.TryGetProperty(property, out var value) && value.ValueKind == JsonValueKind.String
            ? value.GetString()
            : null;
    }

    public static IReadOnlyList<string> GetStringArray(string argumentsJson, string property)
    {
        var root = Parse(argumentsJson);
        return root is { } element && element.TryGetProperty(property, out var value) && value.ValueKind == JsonValueKind.Array
            ? value.EnumerateArray().Where(item => item.ValueKind == JsonValueKind.String).Select(item => item.GetString()!).ToArray()
            : [];
    }

    public static bool GetBoolean(string argumentsJson, string property)
    {
        var root = Parse(argumentsJson);
        return root is { } element && element.TryGetProperty(property, out var value) && value.ValueKind == JsonValueKind.True;
    }

    private static JsonElement? Parse(string argumentsJson)
    {
        try
        {
            using var document = JsonDocument.Parse(argumentsJson);
            return document.RootElement.Clone();
        }
        catch (JsonException)
        {
            return null;
        }
    }
}
