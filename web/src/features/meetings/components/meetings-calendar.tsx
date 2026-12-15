"use client";

import { useMemo, useState } from "react";
import { Button } from "@/components/ui/button";
import { notify } from "@/lib/notify";
import { BookingCalendar, type CalendarDay } from "./booking-calendar";

type Meeting = { id: string; meetingTypeKey: string; startsAt: string; durationMinutes: number; status: string; attendeeName: string; attendeeEmail: string; attendeePhone?: string | null };

const TZ = "America/Mexico_City";
const WEEKDAYS = ["Lu", "Ma", "Mi", "Ju", "Vi", "Sá", "Do"];
const MONTHS = ["enero", "febrero", "marzo", "abril", "mayo", "junio", "julio", "agosto", "septiembre", "octubre", "noviembre", "diciembre"];

const dayKeyOf = (iso: string) => new Date(iso).toLocaleDateString("en-CA", { timeZone: TZ });
const timeLabel = (iso: string) => new Date(iso).toLocaleTimeString("es-MX", { hour: "2-digit", minute: "2-digit", timeZone: TZ });

type MeetingsCalendarProps = {
  meetings: Meeting[];
  typeName: (key: string) => string;
  onCancel: (id: string) => Promise<void>;
  onReload: () => Promise<void>;
};

export function MeetingsCalendar({ meetings, typeName, onCancel, onReload }: MeetingsCalendarProps) {
  const [visible, setVisible] = useState(() => {
    const now = new Date();
    return { year: now.getFullYear(), month: now.getMonth() };
  });
  const [selectedDay, setSelectedDay] = useState<string | null>(null);
  const [rescheduling, setRescheduling] = useState<Meeting | null>(null);
  const [availability, setAvailability] = useState<CalendarDay[]>([]);
  const [slotDate, setSlotDate] = useState<string | null>(null);
  const [newSlot, setNewSlot] = useState<string | null>(null);
  const [busy, setBusy] = useState(false);

  const byDay = useMemo(() => {
    const map = new Map<string, Meeting[]>();
    for (const meeting of meetings) {
      const key = dayKeyOf(meeting.startsAt);
      map.set(key, [...(map.get(key) ?? []), meeting]);
    }
    return map;
  }, [meetings]);

  const firstWeekday = (new Date(visible.year, visible.month, 1).getDay() + 6) % 7;
  const daysInMonth = new Date(visible.year, visible.month + 1, 0).getDate();
  const grid: (number | null)[] = [...Array<null>(firstWeekday).fill(null), ...Array.from({ length: daysInMonth }, (_, i) => i + 1)];
  const keyFor = (day: number) => `${visible.year}-${String(visible.month + 1).padStart(2, "0")}-${String(day).padStart(2, "0")}`;
  const dayMeetings = selectedDay ? (byDay.get(selectedDay) ?? []).sort((a, b) => a.startsAt.localeCompare(b.startsAt)) : [];

  async function startReschedule(meeting: Meeting) {
    setRescheduling(meeting);
    setAvailability([]);
    setSlotDate(null);
    setNewSlot(null);
    const res = await fetch(`/api/meetings/${meeting.id}/availability`);
    if (res.ok) setAvailability((await res.json()) as CalendarDay[]);
    else notify.error("No se pudo cargar la disponibilidad");
  }

  async function confirmReschedule() {
    if (!rescheduling || !newSlot) return;
    setBusy(true);
    const res = await fetch(`/api/meetings/${rescheduling.id}/reschedule`, {
      method: "PUT",
      headers: { "Content-Type": "application/json" },
      body: JSON.stringify({ startsAt: newSlot }),
    });
    setBusy(false);
    if (res.ok) {
      notify.success("Reunión reprogramada");
      setRescheduling(null);
      setNewSlot(null);
      await onReload();
    } else {
      notify.error("No se pudo reprogramar (horario no disponible)");
    }
  }

  return (
    <section className="space-y-4 rounded-2xl border border-border bg-card p-6">
      <div className="flex flex-wrap items-center justify-between gap-3">
        <h2 className="font-heading text-lg font-semibold">Calendario de reuniones</h2>
        <div className="flex items-center gap-2 text-sm">
          <button type="button" className="rounded-full px-2 py-1 text-muted-foreground hover:bg-muted" onClick={() => setVisible((v) => (v.month === 0 ? { year: v.year - 1, month: 11 } : { ...v, month: v.month - 1 }))}>‹</button>
          <span className="min-w-32 text-center font-medium capitalize">{MONTHS[visible.month]} {visible.year}</span>
          <button type="button" className="rounded-full px-2 py-1 text-muted-foreground hover:bg-muted" onClick={() => setVisible((v) => (v.month === 11 ? { year: v.year + 1, month: 0 } : { ...v, month: v.month + 1 }))}>›</button>
        </div>
      </div>

      <div className="grid grid-cols-7 gap-1 text-center text-xs text-muted-foreground">
        {WEEKDAYS.map((d) => <span key={d} className="py-1">{d}</span>)}
      </div>
      <div className="grid grid-cols-7 gap-1">
        {grid.map((day, index) => {
          if (day === null) return <span key={`empty-${index}`} />;
          const key = keyFor(day);
          const items = byDay.get(key) ?? [];
          const isSelected = selectedDay === key;
          return (
            <button key={key} type="button" onClick={() => setSelectedDay(isSelected ? null : key)}
              className={`flex aspect-square flex-col items-center justify-center rounded-lg text-sm transition ${isSelected ? "bg-[var(--brand-gradient)] font-semibold text-white" : items.length > 0 ? "bg-[var(--brand-cyan)]/10 hover:bg-[var(--brand-cyan)]/20" : "text-muted-foreground/60 hover:bg-muted"}`}>
              <span>{day}</span>
              {items.length > 0 && <span className={`text-[10px] ${isSelected ? "text-white/80" : "text-[var(--brand-cyan)]"}`}>{items.length} reu.</span>}
            </button>
          );
        })}
      </div>

      {selectedDay && (
        <div className="space-y-2 rounded-xl border border-border/60 p-4">
          <p className="text-sm font-medium capitalize">{new Date(`${selectedDay}T12:00:00-06:00`).toLocaleDateString("es-MX", { weekday: "long", day: "numeric", month: "long", timeZone: TZ })}</p>
          {dayMeetings.length === 0 && <p className="text-sm text-muted-foreground">Sin reuniones este día.</p>}
          {dayMeetings.map((m) => (
            <div key={m.id} className="flex flex-wrap items-center justify-between gap-2 rounded-lg border border-border/60 px-3 py-2 text-sm">
              <div>
                <span className="font-medium">{timeLabel(m.startsAt)}</span> · {typeName(m.meetingTypeKey)} · {m.attendeeName}
                <div className="text-xs text-muted-foreground">{m.attendeeEmail} · {m.status === "confirmed" ? "Confirmada" : "Cancelada"}</div>
              </div>
              {m.status === "confirmed" && (
                <div className="flex gap-2">
                  <Button size="sm" variant="outline" onClick={() => startReschedule(m)}>Reagendar</Button>
                  <Button size="sm" variant="outline" onClick={() => onCancel(m.id)}>Cancelar</Button>
                </div>
              )}
            </div>
          ))}
        </div>
      )}

      {rescheduling && (
        <div className="space-y-3 rounded-xl border border-border p-4">
          <div className="flex items-center justify-between">
            <p className="text-sm font-medium">Reagendar: {rescheduling.attendeeName} · {new Date(rescheduling.startsAt).toLocaleString("es-MX", { dateStyle: "medium", timeStyle: "short", timeZone: TZ })}</p>
            <Button size="sm" variant="ghost" onClick={() => setRescheduling(null)}>Cerrar</Button>
          </div>
          <BookingCalendar days={availability} selectedDate={slotDate} selectedSlot={newSlot}
            onSelectDay={(date) => { setSlotDate(date); setNewSlot(null); }} onSelectSlot={setNewSlot} />
          <Button disabled={!newSlot || busy} onClick={confirmReschedule}>{busy ? "Guardando…" : "Confirmar nuevo horario"}</Button>
        </div>
      )}
    </section>
  );
}
