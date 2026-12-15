using GelyxLabs.Application.Abstractions.Calendar;
using GelyxLabs.Application.Features.Meetings;
using GelyxLabs.Domain.Entities;
using Xunit;

namespace GelyxLabs.UnitTests;

public sealed class CalendarReconcilerTests
{
    private static readonly DateTimeOffset Start = new(2026, 12, 20, 16, 0, 0, TimeSpan.Zero);

    private static Meeting Meeting(string status = "confirmed") => new()
    {
        Status = status,
        StartsAt = Start,
        DurationMinutes = 60
    };

    [Fact]
    public void CancelledEvent_CancelsTheMeeting()
    {
        var decision = CalendarReconciler.Decide(
            Meeting(),
            new CalendarEventChange("evt", "cancelled", null, null, null));

        Assert.Equal(CalendarMeetingAction.Cancel, decision.Action);
    }

    [Fact]
    public void MovedEvent_ReschedulesAndTakesTheDurationFromGoogle()
    {
        var newStart = Start.AddDays(1);
        var decision = CalendarReconciler.Decide(
            Meeting(),
            new CalendarEventChange("evt", "confirmed", newStart, newStart.AddMinutes(45), "Reunión"));

        Assert.Equal(CalendarMeetingAction.Move, decision.Action);
        Assert.Equal(newStart, decision.StartsAt);
        Assert.Equal(45, decision.DurationMinutes);
    }

    [Fact]
    public void MovedEventWithoutEnd_KeepsTheLocalDuration()
    {
        var decision = CalendarReconciler.Decide(
            Meeting(),
            new CalendarEventChange("evt", "confirmed", Start.AddHours(2), null, null));

        Assert.Equal(CalendarMeetingAction.Move, decision.Action);
        Assert.Null(decision.DurationMinutes);
    }

    [Fact]
    public void SameStart_DoesNothing()
    {
        var decision = CalendarReconciler.Decide(
            Meeting(),
            new CalendarEventChange("evt", "confirmed", Start, Start.AddMinutes(60), null));

        Assert.Equal(CalendarMeetingAction.None, decision.Action);
    }

    [Fact]
    public void AllDayEvent_WithoutDateTime_IsIgnored()
    {
        var decision = CalendarReconciler.Decide(
            Meeting(),
            new CalendarEventChange("evt", "confirmed", null, null, "Feriado"));

        Assert.Equal(CalendarMeetingAction.None, decision.Action);
    }

    [Fact]
    public void AlreadyCancelledMeeting_IsIgnored()
    {
        var decision = CalendarReconciler.Decide(
            Meeting("cancelled"),
            new CalendarEventChange("evt", "cancelled", null, null, null));

        Assert.Equal(CalendarMeetingAction.None, decision.Action);
    }
}
