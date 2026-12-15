namespace GelyxLabs.Application.Features.ClientProjects;

using GelyxLabs.Domain.Entities;

/// <summary>
/// Reminder rules for signed quotes whose deposit receipt has not been verified:
/// up to two reminders, three days apart.
/// </summary>
public static class ReceiptReminders
{
    public const int MaxReminders = 2;
    public const int DaysBetween = 3;

    public static bool ShouldRemind(FinalQuote quote, bool hasVerifiedReceipt, DateTimeOffset now) =>
        quote.Status == FinalQuoteStatuses.SignedBoth &&
        !hasVerifiedReceipt &&
        quote.ReceiptReminderCount < MaxReminders &&
        now - (quote.LastReceiptReminderAt ?? quote.SentAt ?? quote.CreatedAt) >= TimeSpan.FromDays(DaysBetween);
}
