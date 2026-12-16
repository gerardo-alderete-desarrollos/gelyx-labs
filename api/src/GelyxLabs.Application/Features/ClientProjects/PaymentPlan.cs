using System.Text.Json;
using GelyxLabs.Domain.Entities;

namespace GelyxLabs.Application.Features.ClientProjects;

public sealed record PaymentPlanItemDto(string Concept, decimal Percentage, string TriggerType, string? TriggerStatus, DateTimeOffset? DueAt);

public static class PaymentPlanDefaults
{
    public static readonly IReadOnlyList<PaymentPlanItemDto> Template =
    [
        new("Anticipo al iniciar", 50m, "status", "accepted", null),
        new("Avance en primera revisión", 30m, "status", "first_review", null),
        new("Entrega final", 20m, "status", "delivery", null)
    ];

    public static string TemplateJson => JsonSerializer.Serialize(Template, JsonOptions);

    public static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);
}

public static class PaymentPlanCalculator
{
    public static IReadOnlyList<PaymentPlanItemDto> ParseTemplate(string? json)
    {
        if (string.IsNullOrWhiteSpace(json)) return PaymentPlanDefaults.Template;
        var value = json.Trim();
        // String settings are stored as JSON strings; unwrap them before parsing the plan.
        if (value.StartsWith('"') && value.EndsWith('"'))
        {
            try { value = JsonSerializer.Deserialize<string>(value) ?? ""; }
            catch (JsonException) { return PaymentPlanDefaults.Template; }
        }
        if (string.IsNullOrWhiteSpace(value)) return PaymentPlanDefaults.Template;
        try
        {
            var items = JsonSerializer.Deserialize<List<PaymentPlanItemDto>>(value, PaymentPlanDefaults.JsonOptions);
            if (items is null || items.Count == 0) return PaymentPlanDefaults.Template;
            var valid = items.Where(i => !string.IsNullOrWhiteSpace(i.Concept) && i.Percentage > 0).ToArray();
            return valid.Length == 0 ? PaymentPlanDefaults.Template : valid;
        }
        catch (JsonException)
        {
            return PaymentPlanDefaults.Template;
        }
    }

    public static IReadOnlyList<PaymentMilestone> BuildMilestones(Guid projectId, Guid quoteId, decimal total, IReadOnlyList<PaymentPlanItemDto> plan)
    {
        var normalized = Normalize(plan);
        var milestones = new List<PaymentMilestone>(normalized.Count);
        decimal allocated = 0;
        for (var i = 0; i < normalized.Count; i++)
        {
            var item = normalized[i];
            var amount = i == normalized.Count - 1
                ? Math.Round(total - allocated, 2)
                : Math.Round(total * item.Percentage / 100m, 2);
            allocated += amount;
            milestones.Add(new PaymentMilestone
            {
                ClientProjectId = projectId,
                FinalQuoteId = quoteId,
                Concept = item.Concept.Trim(),
                Percentage = item.Percentage,
                Amount = amount,
                TriggerType = NormalizeTriggerType(item.TriggerType),
                TriggerStatus = string.IsNullOrWhiteSpace(item.TriggerStatus) ? null : item.TriggerStatus.Trim(),
                DueAt = item.DueAt,
                Status = "pending",
                SortOrder = i
            });
        }
        return milestones;
    }

    public static IReadOnlyList<PaymentPlanItemDto> Normalize(IReadOnlyList<PaymentPlanItemDto> plan)
    {
        var valid = plan.Where(p => !string.IsNullOrWhiteSpace(p.Concept) && p.Percentage > 0).ToArray();
        var sum = valid.Sum(p => p.Percentage);
        if (sum <= 0) return [];
        if (Math.Abs(sum - 100m) < 0.01m) return valid;
        // Scale to 100 to keep it flexible but consistent.
        return valid.Select(p => p with { Percentage = Math.Round(p.Percentage * 100m / sum, 4) }).ToArray();
    }

    public static string NormalizeTriggerType(string? value) => value is "status" or "date" or "manual" ? value : "manual";

    public static bool SamePlan(IReadOnlyList<PaymentMilestone> existing, IReadOnlyList<PaymentMilestone> proposed) =>
        existing.Count == proposed.Count &&
        existing.OrderBy(m => m.SortOrder).Zip(proposed.OrderBy(m => m.SortOrder)).All(pair =>
            pair.First.Concept == pair.Second.Concept &&
            pair.First.Percentage == pair.Second.Percentage &&
            pair.First.Amount == pair.Second.Amount &&
            pair.First.TriggerType == pair.Second.TriggerType &&
            pair.First.TriggerStatus == pair.Second.TriggerStatus &&
            pair.First.DueAt == pair.Second.DueAt);
}
