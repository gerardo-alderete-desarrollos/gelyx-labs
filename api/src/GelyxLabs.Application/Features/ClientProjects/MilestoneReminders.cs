using GelyxLabs.Domain.Entities;

namespace GelyxLabs.Application.Features.ClientProjects;

public static class MilestoneReminders
{
    public const int MaxReminders = 2;
    public const int DaysBetween = 3;

    public static bool IsOverdue(PaymentMilestone milestone, DateTimeOffset now) =>
        milestone.Status is "pending" or "due" &&
        milestone.DueAt is not null &&
        now - milestone.DueAt.Value >= TimeSpan.FromDays(DaysBetween);

    public static bool ShouldRemind(PaymentMilestone milestone, DateTimeOffset now) =>
        milestone.Status is "due" or "overdue" &&
        milestone.ReminderCount < MaxReminders &&
        now - (milestone.LastReminderAt ?? milestone.DueAt ?? now) >= TimeSpan.FromDays(DaysBetween);
}
