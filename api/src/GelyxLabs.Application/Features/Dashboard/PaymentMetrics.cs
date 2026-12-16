namespace GelyxLabs.Application.Features.Dashboard;

public sealed record PaymentMetricsDto(decimal InvoicedTotal, decimal CollectedTotal, decimal PendingTotal, decimal OverdueTotal);

public static class PaymentMetrics
{
    /// <summary>
    /// Totals over the payment milestones of the active plan. Waived milestones are not
    /// invoiced, paid ones are collected, and the rest are pending (overdue when past due).
    /// </summary>
    public static PaymentMetricsDto FromMilestones(IEnumerable<(decimal Amount, string Status, DateTimeOffset? DueAt)> milestones, DateTimeOffset now)
    {
        var all = milestones.ToArray();
        var open = all.Where(m => m.Status is not ("paid" or "waived")).ToArray();
        return new PaymentMetricsDto(
            InvoicedTotal: all.Where(m => m.Status != "waived").Sum(m => m.Amount),
            CollectedTotal: all.Where(m => m.Status == "paid").Sum(m => m.Amount),
            PendingTotal: open.Sum(m => m.Amount),
            OverdueTotal: open.Where(m => m.DueAt < now).Sum(m => m.Amount));
    }
}
