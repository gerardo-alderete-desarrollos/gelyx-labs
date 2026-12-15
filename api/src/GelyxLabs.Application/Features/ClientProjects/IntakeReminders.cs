namespace GelyxLabs.Application.Features.ClientProjects;

using GelyxLabs.Domain.Entities;

/// <summary>
/// Reminder rules for intakes the client has not completed yet:
/// up to two reminders, three days apart, starting three days after the last contact.
/// </summary>
public static class IntakeReminders
{
    public const int MaxReminders = 2;
    public const int DaysBetween = 3;

    public static bool ShouldRemind(ProjectIntake intake, DateTimeOffset now) =>
        intake.Status is not ("submitted" or "approved") &&
        intake.ReminderCount < MaxReminders &&
        now - (intake.LastReminderAt ?? intake.CreatedAt) >= TimeSpan.FromDays(DaysBetween);
}
