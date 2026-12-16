using GelyxLabs.Application.Features.Dashboard;
using Xunit;

namespace GelyxLabs.UnitTests;

public sealed class PaymentMetricsTests
{
    [Fact]
    public void FromMilestones_SplitsInvoicedCollectedPendingAndOverdue()
    {
        var now = new DateTimeOffset(2026, 12, 15, 12, 0, 0, TimeSpan.Zero);

        var metrics = PaymentMetrics.FromMilestones(
        [
            (1000m, "paid", (DateTimeOffset?)now.AddDays(-10)),
            (500m, "due", (DateTimeOffset?)now.AddDays(-2)),
            (300m, "pending", (DateTimeOffset?)null),
            (200m, "overdue", (DateTimeOffset?)now.AddDays(-5)),
            (100m, "waived", (DateTimeOffset?)null),
        ], now);

        Assert.Equal(2000m, metrics.InvoicedTotal);
        Assert.Equal(1000m, metrics.CollectedTotal);
        Assert.Equal(1000m, metrics.PendingTotal);
        Assert.Equal(700m, metrics.OverdueTotal);
    }

    [Fact]
    public void FromMilestones_WithoutMilestones_ReturnsZeroes()
    {
        var metrics = PaymentMetrics.FromMilestones([], DateTimeOffset.UtcNow);

        Assert.Equal(0m, metrics.InvoicedTotal);
        Assert.Equal(0m, metrics.CollectedTotal);
        Assert.Equal(0m, metrics.PendingTotal);
        Assert.Equal(0m, metrics.OverdueTotal);
    }
}
