using System.Text.Json;
using GelyxLabs.Application.Features.ClientProjects;
using GelyxLabs.Domain.Entities;
using Xunit;

namespace GelyxLabs.UnitTests;

public sealed class PaymentPlanTests
{
    [Fact]
    public void BuildMilestones_AllocatesTheWholeTotal()
    {
        var plan = new[]
        {
            new PaymentPlanItemDto("Anticipo", 33.33m, "status", "accepted", null),
            new PaymentPlanItemDto("Avance", 33.33m, "manual", null, null),
            new PaymentPlanItemDto("Entrega", 33.34m, "date", null, DateTimeOffset.UtcNow.AddDays(15)),
        };

        var milestones = PaymentPlanCalculator.BuildMilestones(Guid.NewGuid(), Guid.NewGuid(), 1001m, plan);

        Assert.Equal(3, milestones.Count);
        Assert.Equal(1001m, milestones.Sum(m => m.Amount));
        Assert.Equal(333.63m, milestones[0].Amount);
        Assert.Equal(333.63m, milestones[1].Amount);
        Assert.Equal(333.74m, milestones[2].Amount);
        Assert.Equal([0, 1, 2], milestones.Select(m => m.SortOrder));
        Assert.All(milestones, m => Assert.Equal("pending", m.Status));
        Assert.Equal("date", milestones[2].TriggerType);
    }

    [Fact]
    public void Normalize_ScalesPercentagesTo100()
    {
        var normalized = PaymentPlanCalculator.Normalize(
        [
            new PaymentPlanItemDto("A", 25, "manual", null, null),
            new PaymentPlanItemDto("B", 25, "manual", null, null),
        ]);

        Assert.Equal(50m, normalized[0].Percentage);
        Assert.Equal(50m, normalized[1].Percentage);
    }

    [Fact]
    public void ParseTemplate_FallsBackToTheDefaultTemplate()
    {
        Assert.Equal(PaymentPlanDefaults.Template, PaymentPlanCalculator.ParseTemplate(null));
        Assert.Equal(PaymentPlanDefaults.Template, PaymentPlanCalculator.ParseTemplate("not-json"));
        Assert.Equal(PaymentPlanDefaults.Template, PaymentPlanCalculator.ParseTemplate("[]"));
        Assert.Equal(PaymentPlanDefaults.Template, PaymentPlanCalculator.ParseTemplate("""[{"concept":"","percentage":0}]"""));
    }

    [Fact]
    public void ParseTemplate_KeepsAValidCustomTemplate()
    {
        var parsed = PaymentPlanCalculator.ParseTemplate("""[{"concept":"Anticipo","percentage":70,"triggerType":"status","triggerStatus":"accepted"}]""");

        Assert.Single(parsed);
        Assert.Equal("Anticipo", parsed[0].Concept);
        Assert.Equal(70m, parsed[0].Percentage);
        Assert.Equal("status", parsed[0].TriggerType);
    }

    [Fact]
    public void ParseTemplate_UnwrapsTheJsonStringStoredInSettings()
    {
        var stored = JsonSerializer.Serialize("""[{"concept":"Anticipo","percentage":100,"triggerType":"manual"}]""");

        var parsed = PaymentPlanCalculator.ParseTemplate(stored);

        Assert.Single(parsed);
        Assert.Equal("Anticipo", parsed[0].Concept);
        Assert.Equal(100m, parsed[0].Percentage);
    }

    [Fact]
    public void Normalize_DropsEmptyOrNonPositiveRows()
    {
        var normalized = PaymentPlanCalculator.Normalize(
        [
            new PaymentPlanItemDto("A", 60, "manual", null, null),
            new PaymentPlanItemDto("", 40, "manual", null, null),
            new PaymentPlanItemDto("B", -10, "manual", null, null),
            new PaymentPlanItemDto("C", 40, "manual", null, null),
        ]);

        Assert.Equal(2, normalized.Count);
        Assert.Equal(["A", "C"], normalized.Select(item => item.Concept));
        Assert.Equal(100m, normalized.Sum(item => item.Percentage));
    }

    [Fact]
    public void SamePlan_ComparesConceptsAmountsAndTriggers()
    {
        var quoteId = Guid.NewGuid();
        var existing = new[]
        {
            new PaymentMilestone { FinalQuoteId = quoteId, Concept = "Anticipo", Percentage = 50, Amount = 580, TriggerType = "status", TriggerStatus = "accepted", SortOrder = 0 },
            new PaymentMilestone { FinalQuoteId = quoteId, Concept = "Entrega", Percentage = 50, Amount = 580, TriggerType = "manual", SortOrder = 1 },
        };
        var same = new[]
        {
            new PaymentMilestone { FinalQuoteId = quoteId, Concept = "Anticipo", Percentage = 50, Amount = 580, TriggerType = "status", TriggerStatus = "accepted", SortOrder = 0 },
            new PaymentMilestone { FinalQuoteId = quoteId, Concept = "Entrega", Percentage = 50, Amount = 580, TriggerType = "manual", SortOrder = 1 },
        };
        var different = new[]
        {
            new PaymentMilestone { FinalQuoteId = quoteId, Concept = "Anticipo", Percentage = 60, Amount = 696, TriggerType = "status", TriggerStatus = "accepted", SortOrder = 0 },
            new PaymentMilestone { FinalQuoteId = quoteId, Concept = "Entrega", Percentage = 40, Amount = 464, TriggerType = "manual", SortOrder = 1 },
        };

        Assert.True(PaymentPlanCalculator.SamePlan(existing, same));
        Assert.False(PaymentPlanCalculator.SamePlan(existing, different));
        Assert.False(PaymentPlanCalculator.SamePlan(existing, [existing[0]]));
    }

    [Fact]
    public void MilestoneReminders_RespectStatusScheduleAndLimits()
    {
        var now = new DateTimeOffset(2026, 12, 15, 12, 0, 0, TimeSpan.Zero);
        var milestone = new PaymentMilestone { Status = "due", DueAt = now.AddDays(-4) };

        Assert.True(MilestoneReminders.IsOverdue(milestone, now));
        Assert.True(MilestoneReminders.ShouldRemind(milestone, now));

        milestone.LastReminderAt = now.AddDays(-1);
        Assert.False(MilestoneReminders.ShouldRemind(milestone, now));

        milestone.LastReminderAt = now.AddDays(-4);
        milestone.ReminderCount = MilestoneReminders.MaxReminders;
        Assert.False(MilestoneReminders.ShouldRemind(milestone, now));

        milestone.ReminderCount = 0;
        milestone.Status = "paid";
        Assert.False(MilestoneReminders.IsOverdue(milestone, now));
        Assert.False(MilestoneReminders.ShouldRemind(milestone, now));
    }
}
