using GelyxLabs.Application.Features.Meetings;
using GelyxLabs.Domain.Entities;
using Xunit;

namespace GelyxLabs.UnitTests;

public sealed class MeetingsAvailabilityTests
{
    private static readonly DateTimeOffset Monday6am = new(2026, 12, 14, 6, 0, 0, TimeSpan.FromHours(-6));

    private static Meeting Busy(DateTime localStart, int minutes = 60) => new()
    {
        StartsAt = new DateTimeOffset(localStart, TimeSpan.FromHours(-6)),
        DurationMinutes = minutes,
        Status = "confirmed"
    };

    [Fact]
    public void Compute_OffersMondayToSaturdayBetween8And22()
    {
        var days = MeetingAvailability.Compute(Monday6am, 7, 60, 1, [], []);

        Assert.Equal(new DateOnly(2026, 12, 14), days[0].Date);
        // 08:00 local = 14:00 UTC
        Assert.Equal(new DateTimeOffset(2026, 12, 14, 14, 0, 0, TimeSpan.Zero), days[0].Slots[0].StartsAt);
        // Last 60-min slot starts at 21:00 local = 03:00 UTC next day
        Assert.Equal(new DateTimeOffset(2026, 12, 15, 3, 0, 0, TimeSpan.Zero), days[0].Slots[^1].StartsAt);
        Assert.DoesNotContain(days, d => d.Date.DayOfWeek == DayOfWeek.Sunday);
    }

    [Fact]
    public void Compute_SkipsHolidays()
    {
        var holidays = new HashSet<DateOnly> { new(2026, 12, 15) };
        var days = MeetingAvailability.Compute(Monday6am, 2, 60, 1, holidays, []);
        Assert.DoesNotContain(days, d => d.Date == new DateOnly(2026, 12, 15));
    }

    [Fact]
    public void Compute_RemovesSlotsWhenTheOnlyAdvisorIsBusy()
    {
        var busy = Busy(new DateTime(2026, 12, 14, 10, 0, 0));
        var days = MeetingAvailability.Compute(Monday6am, 1, 60, 1, [], [busy]);
        var starts = days[0].Slots.Select(s => s.StartsAt).ToHashSet();

        // 09:00-10:00 ends when the meeting starts, 11:00 starts when it ends.
        Assert.Contains(new DateTimeOffset(2026, 12, 14, 15, 0, 0, TimeSpan.Zero), starts); // 09:00 local
        Assert.DoesNotContain(new DateTimeOffset(2026, 12, 14, 16, 0, 0, TimeSpan.Zero), starts); // 10:00 local
        Assert.DoesNotContain(new DateTimeOffset(2026, 12, 14, 16, 30, 0, TimeSpan.Zero), starts); // 10:30 local
        Assert.Contains(new DateTimeOffset(2026, 12, 14, 17, 0, 0, TimeSpan.Zero), starts); // 11:00 local
    }

    [Fact]
    public void Compute_KeepsSlotWithCapacityWhenOneOfTwoAdvisorsIsBusy()
    {
        var busy = Busy(new DateTime(2026, 12, 14, 10, 0, 0));
        var days = MeetingAvailability.Compute(Monday6am, 1, 60, 2, [], [busy]);
        var slot = days[0].Slots.Single(s => s.StartsAt == new DateTimeOffset(2026, 12, 14, 16, 0, 0, TimeSpan.Zero));
        Assert.Equal(1, slot.AvailableAdvisors);
    }

    [Fact]
    public void Compute_RespectsMinNotice()
    {
        var now = new DateTimeOffset(2026, 12, 14, 9, 0, 0, TimeSpan.FromHours(-6));
        var days = MeetingAvailability.Compute(now, 1, 60, 1, [], []);
        Assert.Equal(new DateTimeOffset(2026, 12, 14, 16, 0, 0, TimeSpan.Zero), days[0].Slots[0].StartsAt); // 10:00 local
    }

    [Fact]
    public void Ics_ContainsEventInUtcWithRequestMethod()
    {
        var ics = IcsBuilder.Build(Guid.NewGuid(), "Reunión GELYX, inicial", "Detalle; con acentos",
            new DateTimeOffset(2026, 12, 15, 16, 0, 0, TimeSpan.Zero),
            new DateTimeOffset(2026, 12, 15, 17, 0, 0, TimeSpan.Zero),
            "gelyxlabs@gmail.com", "cliente@example.com");

        Assert.Contains("BEGIN:VCALENDAR", ics);
        Assert.Contains("METHOD:REQUEST", ics);
        Assert.Contains("DTSTART:20261215T160000Z", ics);
        Assert.Contains("DTEND:20261215T170000Z", ics);
        Assert.Contains("SUMMARY:Reunión GELYX\\, inicial", ics);
        Assert.Contains("ATTENDEE;CN=Cliente;RSVP=TRUE:mailto:cliente@example.com", ics);
    }

    [Fact]
    public void GoogleCalendarLink_EncodesEvent()
    {
        var link = IcsBuilder.GoogleCalendarLink("Reunión GELYX Labs", "Detalles",
            new DateTimeOffset(2026, 12, 15, 16, 0, 0, TimeSpan.Zero),
            new DateTimeOffset(2026, 12, 15, 17, 0, 0, TimeSpan.Zero));
        Assert.StartsWith("https://calendar.google.com/calendar/render?action=TEMPLATE", link);
        Assert.Contains("dates=20261215T160000Z%2F20261215T170000Z", link);
        Assert.Contains("text=Reuni", link);
    }
}
