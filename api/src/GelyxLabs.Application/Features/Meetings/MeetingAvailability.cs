namespace GelyxLabs.Application.Features.Meetings;

using GelyxLabs.Domain.Entities;

/// <summary>
/// Pure availability logic for meeting booking.
/// Business hours: Monday to Saturday, 08:00-22:00 America/Mexico_City.
/// Slots are offered every 30 minutes; Sundays and holidays are excluded.
/// Capacity is the number of active advisors free for the whole slot.
/// </summary>
public static class MeetingAvailability
{
    public const int SlotStepMinutes = 30;
    public const int WorkdayStartHour = 8;
    public const int WorkdayEndHour = 22;
    public static readonly TimeSpan MinNotice = TimeSpan.FromHours(1);

    private static readonly TimeZoneInfo MexicoCity = ResolveTimeZone();

    public static TimeZoneInfo TimeZone => MexicoCity;

    public static IReadOnlyList<DaySlotsDto> Compute(
        DateTimeOffset now,
        int days,
        int durationMinutes,
        int advisorCount,
        IReadOnlyCollection<DateOnly> holidays,
        IReadOnlyCollection<Meeting> meetings)
    {
        var result = new List<DaySlotsDto>();
        if (advisorCount <= 0 || durationMinutes <= 0) return result;

        var localNow = TimeZoneInfo.ConvertTime(now, MexicoCity);
        for (var i = 0; i < days; i++)
        {
            var date = DateOnly.FromDateTime(localNow.Date.AddDays(i));
            if (date.DayOfWeek == DayOfWeek.Sunday) continue;
            if (holidays.Contains(date)) continue;

            var slots = new List<SlotDto>();
            var dayStart = date.ToDateTime(new TimeOnly(WorkdayStartHour, 0));
            var dayEnd = date.ToDateTime(new TimeOnly(WorkdayEndHour, 0));
            for (var t = dayStart; t.AddMinutes(durationMinutes) <= dayEnd; t = t.AddMinutes(SlotStepMinutes))
            {
                var startLocal = new DateTimeOffset(t, MexicoCity.GetUtcOffset(t));
                if (startLocal < now.Add(MinNotice)) continue;
                var end = startLocal.AddMinutes(durationMinutes);
                var overlapping = meetings.Count(m =>
                    m.Status == "confirmed" &&
                    m.StartsAt < end &&
                    m.StartsAt.AddMinutes(m.DurationMinutes) > startLocal);
                var free = advisorCount - overlapping;
                if (free > 0) slots.Add(new SlotDto(startLocal.ToUniversalTime(), free));
            }
            if (slots.Count > 0) result.Add(new DaySlotsDto(date, slots));
        }
        return result;
    }

    public static bool IsOffered(IReadOnlyList<DaySlotsDto> days, DateTimeOffset startsAt) =>
        days.Any(d => d.Slots.Any(s => s.StartsAt == startsAt));

    private static TimeZoneInfo ResolveTimeZone()
    {
        foreach (var id in new[] { "America/Mexico_City", "America/Guatemala" })
        {
            try
            {
                return TimeZoneInfo.FindSystemTimeZoneById(id);
            }
            catch (TimeZoneNotFoundException)
            {
            }
        }
        // Mexico City no longer observes DST: fixed UTC-6 is a safe fallback.
        return TimeZoneInfo.CreateCustomTimeZone("America/Mexico_City", TimeSpan.FromHours(-6), "America/Mexico_City", "America/Mexico_City");
    }
}
