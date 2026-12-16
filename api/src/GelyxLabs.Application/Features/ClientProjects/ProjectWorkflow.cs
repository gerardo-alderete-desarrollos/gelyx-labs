using GelyxLabs.Domain.Entities;

namespace GelyxLabs.Application.Features.ClientProjects;

public sealed record ProjectSignals(
    bool QuoteSigned,
    bool IntakeApproved,
    bool FirstPaymentReceived,
    bool LastPaymentReceived);

/// <summary>
/// Canonical project lifecycle. Automation only moves forward; going back is a
/// manual override with a reason.
/// </summary>
public static class ProjectWorkflow
{
    public static readonly string[] Order =
        ["quoted", "accepted", "intake", "in_development", "first_review", "delivery", "done", "support", "no_support"];

    public const int WarrantyDays = 90;

    public static int StageOf(string status) =>
        Array.IndexOf(Order, status) is var index and >= 0 ? index : 0;

    public static bool IsForward(string from, string to) => StageOf(to) > StageOf(from);

    /// <summary>The status the project should reach automatically, or null when a human must act.</summary>
    public static string? NextStatus(string current, ProjectSignals signals)
    {
        if ((current is "quoted" or "accepted") && signals.QuoteSigned) return "intake";
        if ((current is "accepted" or "intake") && signals.IntakeApproved && signals.FirstPaymentReceived) return "in_development";
        if ((current is "in_development" or "first_review") && signals.LastPaymentReceived) return "delivery";
        if (current == "done") return "support";
        return null;
    }

    /// <summary>Milestones that become due when the project reaches the given status.</summary>
    public static IReadOnlyList<PaymentMilestone> MilestonesTriggeredBy(string status, IEnumerable<PaymentMilestone> milestones) =>
        milestones.Where(m => m.TriggerType == "status" && m.TriggerStatus == status && m.Status == "pending").ToArray();

    public static bool WarrantyExpired(DateTimeOffset? completedAt, DateTimeOffset now) =>
        completedAt is not null && now - completedAt.Value >= TimeSpan.FromDays(WarrantyDays);
}

public interface IProjectStatusAutomation
{
    /// <summary>Advances the project when its signals allow it. Returns the new status or null.</summary>
    Task<string?> AdvanceAsync(Guid projectId, string reason, CancellationToken cancellationToken);
}

public sealed class ProjectStatusAutomation(
    IClientProjectsRepository projects,
    IFinalQuotesRepository quotes,
    GelyxLabs.Application.Abstractions.Audit.IAuditLogger auditLogger) : IProjectStatusAutomation
{
    public async Task<string?> AdvanceAsync(Guid projectId, string reason, CancellationToken cancellationToken)
    {
        var project = await projects.FindProjectAsync(projectId, cancellationToken);
        if (project is null) return null;

        var quote = (await quotes.GetFinalQuotesAsync(projectId, cancellationToken))
            .OrderByDescending(q => q.Version)
            .FirstOrDefault(q => q.Status != FinalQuoteStatuses.Superseded);
        var intake = await projects.FindIntakeByProjectAsync(projectId, cancellationToken);
        var ordered = (await quotes.GetMilestonesForUpdateAsync(projectId, cancellationToken))
            .OrderBy(m => m.SortOrder).ToArray();
        var receipts = await quotes.GetReceiptsAsync(projectId, cancellationToken);
        var signals = new ProjectSignals(
            QuoteSigned: quote?.Status == FinalQuoteStatuses.SignedBoth,
            IntakeApproved: intake?.Status == "approved",
            FirstPaymentReceived: (ordered.Length > 0 && ordered[0].Status == "paid") || receipts.Any(r => r.Status == "verified"),
            LastPaymentReceived: ordered.Length > 0 && ordered[^1].Status == "paid");

        var target = ProjectWorkflow.NextStatus(project.Status, signals);
        if (target is null || !ProjectWorkflow.IsForward(project.Status, target)) return null;

        var from = project.Status;
        var now = DateTimeOffset.UtcNow;
        project.Status = target;
        if (target == "done") project.CompletedAt = now;
        if (target is "in_development" or "first_review" or "delivery" or "done") project.StartedAt ??= now;

        var triggered = ProjectWorkflow.MilestonesTriggeredBy(target, ordered);
        foreach (var milestone in triggered)
        {
            milestone.Status = "due";
            milestone.DueAt ??= now;
        }

        await projects.SaveChangesAsync(cancellationToken);
        await auditLogger.LogAsync("client_project.status_automated", "client_project", project.Id.ToString(),
            new Dictionary<string, object?>
            {
                ["from"] = from,
                ["to"] = target,
                ["reason"] = reason,
                ["milestonesTriggered"] = triggered.Count
            }, cancellationToken);
        return target;
    }
}
