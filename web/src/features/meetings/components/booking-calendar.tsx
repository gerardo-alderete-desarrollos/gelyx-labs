"use client";

import { useMemo, useState } from "react";

export type CalendarSlot = { startsAt: string; availableAdvisors: number };
export type CalendarDay = { date: string; slots: CalendarSlot[] };

type PublicLang = "es" | "en";

type BookingCalendarProps = {
  days: CalendarDay[];
  lang?: PublicLang;
  selectedDate: string | null;
  selectedSlot: string | null;
  onSelectDay: (date: string) => void;
  onSelectSlot: (startsAt: string) => void;
};

const TZ = "America/Mexico_City";

const TEXT = {
  es: {
    weekdays: ["Lu", "Ma", "Mi", "Ju", "Vi", "Sá", "Do"],
    months: ["enero", "febrero", "marzo", "abril", "mayo", "junio", "julio", "agosto", "septiembre", "octubre", "noviembre", "diciembre"],
    locale: "es-MX",
    previousMonth: "Mes anterior",
    nextMonth: "Mes siguiente",
    availableSlots: (count: number) => `${count} horarios disponibles`,
    noSlots: "sin horarios disponibles",
    highlightedNote: "Los días resaltados tienen horarios disponibles.",
    pickDay: "Selecciona un día",
    mexicoTime: (time: string) => `${time} hora de Ciudad de México`,
    timezoneNote: "Hora de Ciudad de México · tu zona horaria: ",
    noSlotsThisDay: "Sin horarios disponibles este día.",
    pickDayHint: "Elige un día del calendario para ver los horarios.",
    noAvailability: "No hay horarios disponibles por el momento. Escríbenos a gelyxlabs@gmail.com.",
  },
  en: {
    weekdays: ["Mo", "Tu", "We", "Th", "Fr", "Sa", "Su"],
    months: ["January", "February", "March", "April", "May", "June", "July", "August", "September", "October", "November", "December"],
    locale: "en-US",
    previousMonth: "Previous month",
    nextMonth: "Next month",
    availableSlots: (count: number) => `${count} available time slots`,
    noSlots: "no available time slots",
    highlightedNote: "Highlighted days have available time slots.",
    pickDay: "Pick a day",
    mexicoTime: (time: string) => `${time} Mexico City time`,
    timezoneNote: "Mexico City time · your time zone: ",
    noSlotsThisDay: "No available time slots this day.",
    pickDayHint: "Pick a day in the calendar to see the time slots.",
    noAvailability: "No time slots available right now. Write to gelyxlabs@gmail.com.",
  },
} as const;

const timeLabel = (iso: string, locale: string) =>
  new Date(iso).toLocaleTimeString(locale, { hour: "2-digit", minute: "2-digit", timeZone: TZ });

const dayKey = (year: number, month: number, day: number) =>
  `${year}-${String(month + 1).padStart(2, "0")}-${String(day).padStart(2, "0")}`;

export function BookingCalendar({ days, lang = "es", selectedDate, selectedSlot, onSelectDay, onSelectSlot }: BookingCalendarProps) {
  const t = TEXT[lang];
  const [monthIndex, setMonthIndex] = useState(0);

  const availability = useMemo(() => new Map(days.map((d) => [d.date, d.slots])), [days]);

  const months = useMemo(() => {
    const dates = [...availability.keys()].sort();
    if (dates.length === 0) return [] as { year: number; month: number }[];
    const first = new Date(`${dates[0]}T12:00:00-06:00`);
    const last = new Date(`${dates[dates.length - 1]}T12:00:00-06:00`);
    const list: { year: number; month: number }[] = [];
    const cursor = new Date(first.getFullYear(), first.getMonth(), 1);
    const end = new Date(last.getFullYear(), last.getMonth(), 1);
    while (cursor <= end) {
      list.push({ year: cursor.getFullYear(), month: cursor.getMonth() });
      cursor.setMonth(cursor.getMonth() + 1);
    }
    return list;
  }, [availability]);

  const safeIndex = Math.min(monthIndex, Math.max(0, months.length - 1));
  const currentMonth = months[safeIndex];

  const grid = useMemo(() => {
    if (!currentMonth) return [] as (number | null)[];
    const firstWeekday = (new Date(currentMonth.year, currentMonth.month, 1).getDay() + 6) % 7;
    const daysInMonth = new Date(currentMonth.year, currentMonth.month + 1, 0).getDate();
    return [
      ...Array<null>(firstWeekday).fill(null),
      ...Array.from({ length: daysInMonth }, (_, i) => i + 1),
    ];
  }, [currentMonth]);

  const daySlots = selectedDate ? availability.get(selectedDate) ?? [] : [];

  if (availability.size === 0) {
    return <p className="text-sm text-muted-foreground">{t.noAvailability}</p>;
  }

  return (
    <div className="grid gap-6 md:grid-cols-2">
      <div className="rounded-2xl border border-border p-5">
        <div className="flex items-center justify-between">
          <button type="button" aria-label={t.previousMonth} onClick={() => setMonthIndex(Math.max(0, safeIndex - 1))} disabled={safeIndex === 0}
            className="rounded-full px-2 py-1 text-muted-foreground transition hover:bg-muted disabled:opacity-30">‹</button>
          <p className="font-heading text-sm font-semibold capitalize">
            {currentMonth ? `${t.months[currentMonth.month]} ${currentMonth.year}` : ""}
          </p>
          <button type="button" aria-label={t.nextMonth} onClick={() => setMonthIndex(Math.min(months.length - 1, safeIndex + 1))} disabled={safeIndex >= months.length - 1}
            className="rounded-full px-2 py-1 text-muted-foreground transition hover:bg-muted disabled:opacity-30">›</button>
        </div>
        <div className="mt-4 grid grid-cols-7 gap-1 text-center text-xs text-muted-foreground">
          {t.weekdays.map((d) => <span key={d} className="py-1">{d}</span>)}
        </div>
        <div className="mt-1 grid grid-cols-7 gap-1">
          {grid.map((day, index) => {
            if (day === null || !currentMonth) return <span key={`empty-${index}`} />;
            const key = dayKey(currentMonth.year, currentMonth.month, day);
            const slots = availability.get(key);
            const enabled = !!slots && slots.length > 0;
            const isSelected = selectedDate === key;
            return (
              <button key={key} type="button" disabled={!enabled} onClick={() => onSelectDay(key)}
                aria-pressed={isSelected}
                aria-label={`${new Date(`${key}T12:00:00-06:00`).toLocaleDateString(t.locale, { weekday: "long", day: "numeric", month: "long", timeZone: TZ })}${enabled ? `, ${t.availableSlots(slots?.length ?? 0)}` : `, ${t.noSlots}`}`}
                className={`aspect-square rounded-lg text-sm transition focus-visible:outline-none focus-visible:ring-2 focus-visible:ring-ring ${isSelected ? "bg-[var(--brand-gradient)] font-semibold text-white" : enabled ? "bg-[var(--brand-cyan)]/10 text-foreground hover:bg-[var(--brand-cyan)]/20" : "text-muted-foreground/40"}`}>
                {day}
              </button>
            );
          })}
        </div>
        <p className="mt-4 text-xs text-muted-foreground">{t.highlightedNote}</p>
      </div>

      <div className="rounded-2xl border border-border p-5">
        <p className="font-heading text-sm font-semibold capitalize">
          {selectedDate ? new Date(`${selectedDate}T12:00:00-06:00`).toLocaleDateString(t.locale, { weekday: "long", day: "numeric", month: "long", timeZone: TZ }) : t.pickDay}
        </p>
        {selectedDate && daySlots.length > 0 ? (
          <div className="mt-4 flex flex-wrap gap-2">
            {daySlots.map((slot) => (
              <button key={slot.startsAt} type="button" onClick={() => onSelectSlot(slot.startsAt)}
                aria-pressed={selectedSlot === slot.startsAt}
                aria-label={t.mexicoTime(timeLabel(slot.startsAt, t.locale))}
                className={`rounded-full border px-3 py-1.5 text-sm transition focus-visible:outline-none focus-visible:ring-2 focus-visible:ring-ring ${selectedSlot === slot.startsAt ? "border-transparent bg-[var(--brand-gradient)] text-white" : "border-border hover:bg-muted"}`}>
                {timeLabel(slot.startsAt, t.locale)}
              </button>
            ))}
            <p className="mt-1 w-full text-xs text-muted-foreground" suppressHydrationWarning>
              {t.timezoneNote}{Intl.DateTimeFormat().resolvedOptions().timeZone}
            </p>
          </div>
        ) : (
          <p className="mt-4 text-sm text-muted-foreground">
            {selectedDate ? t.noSlotsThisDay : t.pickDayHint}
          </p>
        )}
      </div>
    </div>
  );
}
