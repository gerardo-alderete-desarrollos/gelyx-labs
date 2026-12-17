namespace GelyxLabs.Application.Features.GelyxAi;

using System.Globalization;
using System.Text;
using System.Text.Json;
using GelyxLabs.Application.Abstractions.Audit;
using GelyxLabs.Application.Features.Dashboard;
using GelyxLabs.Application.Features.Leads;
using GelyxLabs.Domain.Common;
using GelyxLabs.Domain.Entities;

/// <summary>Admin-assistant tools: they only read or write through authorized application services.</summary>
public sealed class SearchLeadsTool(ILeadsRepository leads) : IAiTool
{
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);

    public string Key => "search_leads";
    public string? RequiredPermission => "leads.read";
    public string Description => "Searches leads by name/e-mail text and optional status. Returns a short list with ids.";
    public string ParametersJsonSchema =>
        """{"type":"object","properties":{"search":{"type":"string"},"status":{"type":"string","description":"new, contacted, quoted, won, lost..."}},"additionalProperties":false}""";

    public async Task<Result<string>> ExecuteAsync(string argumentsJson, AiToolContext context, CancellationToken cancellationToken)
    {
        var search = AiToolArguments.GetString(argumentsJson, "search");
        var status = AiToolArguments.GetString(argumentsJson, "status");
        var page = await leads.GetLeadsAsync(status, search, 1, 10, cancellationToken);
        var items = page.Items.Select(lead => new { id = lead.Id, name = lead.Name, email = lead.Email, status = lead.Status, projectType = lead.ProjectType, createdAt = lead.CreatedAt });
        return Result.Success(JsonSerializer.Serialize(new { total = page.Total, items }, JsonOptions));
    }
}

public sealed class GetLeadDetailsTool(ILeadsRepository leads) : IAiTool
{
    public string Key => "get_lead_details";
    public string? RequiredPermission => "leads.read";
    public string Description => "Returns the full details of one lead (contact, status, notes, quote total).";
    public string ParametersJsonSchema =>
        """{"type":"object","properties":{"leadId":{"type":"string","description":"Lead GUID"}},"required":["leadId"],"additionalProperties":false}""";

    public async Task<Result<string>> ExecuteAsync(string argumentsJson, AiToolContext context, CancellationToken cancellationToken)
    {
        if (!Guid.TryParse(AiToolArguments.GetString(argumentsJson, "leadId"), out var leadId))
            return Result.Failure<string>(GelyxAiError.InvalidArguments);
        var lead = await leads.GetLeadAsync(leadId, cancellationToken);
        if (lead is null) return Result.Failure<string>(LeadsError.NotFound);
        return Result.Success(JsonSerializer.Serialize(new
        {
            id = lead.Id,
            name = lead.Name,
            email = lead.Email,
            phone = lead.Phone,
            company = lead.Company,
            status = lead.Status,
            notes = lead.Notes,
            projectType = lead.ProjectType,
            timeline = lead.Timeline,
            preferredContact = lead.PreferredContact,
            message = lead.Message,
            quoteTotal = lead.QuoteTotal,
            createdAt = lead.CreatedAt,
            contactedAt = lead.ContactedAt,
            respondedAt = lead.RespondedAt
        }, JsonOptions));
    }

    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);
}

/// <summary>Returns a conversation transcript so the assistant can summarize it.</summary>
public sealed class SummarizeConversationTool(IGelyxAiRepository repository) : IAiTool
{
    private const int MaxCharacters = 8000;

    public string Key => "summarize_conversation";
    public string? RequiredPermission => "gelyx-ai.read";
    public string Description => "Returns the transcript (and stored summary) of a conversation by conversationId or leadId, so you can summarize it.";
    public string ParametersJsonSchema =>
        """{"type":"object","properties":{"conversationId":{"type":"string"},"leadId":{"type":"string"}},"additionalProperties":false}""";

    public async Task<Result<string>> ExecuteAsync(string argumentsJson, AiToolContext context, CancellationToken cancellationToken)
    {
        Conversation? conversation = null;
        if (Guid.TryParse(AiToolArguments.GetString(argumentsJson, "conversationId"), out var conversationId))
            conversation = await repository.FindConversationAsync(conversationId, context.WorkspaceId, cancellationToken);
        else if (Guid.TryParse(AiToolArguments.GetString(argumentsJson, "leadId"), out var leadId))
            conversation = await repository.FindLatestConversationByLeadAsync(context.WorkspaceId, leadId, cancellationToken);
        if (conversation is null) return Result.Failure<string>(GelyxAiError.ConversationNotFound);

        var messages = await repository.GetMessagesAsync(conversation.Id, 50, cancellationToken);
        var transcript = new StringBuilder();
        foreach (var message in messages)
        {
            if (transcript.Length >= MaxCharacters) break;
            transcript.AppendLine($"{message.Role}: {message.Content}");
        }
        var text = transcript.ToString();
        if (text.Length > MaxCharacters) text = text[..MaxCharacters];
        return Result.Success(JsonSerializer.Serialize(new
        {
            conversationId = conversation.Id,
            channel = conversation.Channel,
            status = conversation.Status,
            summary = conversation.Summary,
            transcript = text
        }, new JsonSerializerOptions(JsonSerializerDefaults.Web)));
    }
}

public sealed class GetPendingFollowUpsTool(IGelyxAiRepository repository) : IAiTool
{
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);

    public string Key => "get_pending_followups";
    public string? RequiredPermission => "gelyx-ai.read";
    public string Description => "Lists the open commercial follow-up tasks (overdue first).";
    public string ParametersJsonSchema => """{"type":"object","properties":{},"additionalProperties":false}""";

    public async Task<Result<string>> ExecuteAsync(string argumentsJson, AiToolContext context, CancellationToken cancellationToken)
    {
        var tasks = await repository.GetFollowUpTasksAsync(context.WorkspaceId, "open", cancellationToken);
        var items = tasks
            .OrderBy(task => task.DueAt ?? DateTimeOffset.MaxValue)
            .Select(task => new { id = task.Id, title = task.Title, notes = task.Notes, leadId = task.LeadId, dueAt = task.DueAt, createdAt = task.CreatedAt });
        return Result.Success(JsonSerializer.Serialize(items, JsonOptions));
    }
}

/// <summary>Creates a follow-up task. It only runs after an explicit human confirmation.</summary>
public sealed class CreateFollowUpTaskTool(IGelyxAiRepository repository, IAuditLogger auditLogger) : IAiTool
{
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);

    public string Key => "create_followup_task";
    public string? RequiredPermission => "gelyx-ai.use";
    public string Description =>
        "Creates a commercial follow-up task. Ask the user for confirmation first and only then call it with confirmed=true.";
    public string ParametersJsonSchema =>
        """{"type":"object","properties":{"title":{"type":"string"},"notes":{"type":"string"},"leadId":{"type":"string"},"dueAt":{"type":"string","description":"ISO date"},"confirmed":{"type":"boolean","description":"True only when the user explicitly confirmed"}},"required":["title","confirmed"],"additionalProperties":false}""";

    public async Task<Result<string>> ExecuteAsync(string argumentsJson, AiToolContext context, CancellationToken cancellationToken)
    {
        if (!AiToolArguments.GetBoolean(argumentsJson, "confirmed"))
            return Result.Failure<string>(GelyxAiError.HumanConfirmationRequired);
        var title = AiToolArguments.GetString(argumentsJson, "title")?.Trim();
        if (string.IsNullOrWhiteSpace(title)) return Result.Failure<string>(GelyxAiError.InvalidArguments);
        var task = new FollowUpTask
        {
            WorkspaceId = context.WorkspaceId,
            Title = title,
            Notes = AiToolArguments.GetString(argumentsJson, "notes"),
            LeadId = Guid.TryParse(AiToolArguments.GetString(argumentsJson, "leadId"), out var leadId) ? leadId : null,
            DueAt = DateTimeOffset.TryParse(AiToolArguments.GetString(argumentsJson, "dueAt"), CultureInfo.InvariantCulture, DateTimeStyles.AssumeUniversal, out var dueAt) ? dueAt : null,
            CreatedByUserId = context.UserId
        };
        await repository.AddFollowUpTaskAsync(task, cancellationToken);
        await repository.SaveChangesAsync(cancellationToken);
        await auditLogger.LogAsync("gelyx_ai.followup_created", "follow_up_task", task.Id.ToString(),
            new Dictionary<string, object?> { ["title"] = task.Title, ["leadId"] = task.LeadId }, cancellationToken);
        return Result.Success(JsonSerializer.Serialize(new { status = "created", id = task.Id }, JsonOptions));
    }
}

/// <summary>Builds a ready-to-review e-mail draft; it is never sent.</summary>
public sealed class DraftFollowUpEmailTool(ILeadsRepository leads) : IAiTool
{
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);

    public string Key => "draft_followup_email";
    public string? RequiredPermission => "leads.read";
    public string Description => "Builds a follow-up e-mail draft (subject and body) for a lead. Nothing is sent.";
    public string ParametersJsonSchema =>
        """{"type":"object","properties":{"leadId":{"type":"string"},"purpose":{"type":"string","description":"Why we follow up, in the user words"}},"required":["leadId"],"additionalProperties":false}""";

    public async Task<Result<string>> ExecuteAsync(string argumentsJson, AiToolContext context, CancellationToken cancellationToken)
    {
        if (!Guid.TryParse(AiToolArguments.GetString(argumentsJson, "leadId"), out var leadId))
            return Result.Failure<string>(GelyxAiError.InvalidArguments);
        var lead = await leads.GetLeadAsync(leadId, cancellationToken);
        if (lead is null) return Result.Failure<string>(LeadsError.NotFound);
        var purpose = AiToolArguments.GetString(argumentsJson, "purpose")?.Trim();
        var firstName = lead.Name.Split(' ', StringSplitOptions.RemoveEmptyEntries).FirstOrDefault() ?? lead.Name;
        var subject = $"Seguimiento · GELYX Labs{(string.IsNullOrWhiteSpace(lead.ProjectType) ? "" : $" · {lead.ProjectType}")}";
        var body = $"""
            Hola {firstName}:

            {(string.IsNullOrWhiteSpace(purpose) ? "Retomo tu solicitud con GELYX Labs para darle seguimiento." : purpose)}

            Si te parece, responde a este correo y coordinamos una llamada breve para revisar tu proyecto.

            Saludos,
            Equipo GELYX Labs
            gelyxlabs@gmail.com
            """;
        return Result.Success(JsonSerializer.Serialize(new { to = lead.Email, subject, body, sent = false }, JsonOptions));
    }
}

public sealed class GetSalesMetricsTool(IDashboardMetricsRepository metrics) : IAiTool
{
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);

    public string Key => "get_sales_metrics";
    public string? RequiredPermission => "dashboard.access";
    public string Description => "Returns the sales dashboard metrics (leads, quotes, collected, pending, overdue).";
    public string ParametersJsonSchema => """{"type":"object","properties":{},"additionalProperties":false}""";

    public async Task<Result<string>> ExecuteAsync(string argumentsJson, AiToolContext context, CancellationToken cancellationToken)
    {
        var value = await metrics.GetMetricsAsync(DateTimeOffset.UtcNow, cancellationToken);
        return Result.Success(JsonSerializer.Serialize(new
        {
            newLeads = value.NewLeads,
            leadsThisMonth = value.LeadsThisMonth,
            upcomingMeetings = value.UpcomingMeetings,
            activeProjects = value.ActiveProjects,
            signedQuotes = value.SignedQuotes,
            signedQuotesTotal = value.SignedQuotesTotal,
            invoicedTotal = value.InvoicedTotal,
            collectedTotal = value.CollectedTotal,
            pendingTotal = value.PendingTotal,
            overdueTotal = value.OverdueTotal
        }, JsonOptions));
    }
}
