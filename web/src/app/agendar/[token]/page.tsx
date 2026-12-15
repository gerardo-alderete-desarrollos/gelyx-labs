"use client";

import { useEffect, useMemo, useState } from "react";
import { useParams } from "next/navigation";
import { Button } from "@/components/ui/button";
import { Input } from "@/components/ui/input";

type Slot = { startsAt: string; availableAdvisors: number };
type DaySlots = { date: string; slots: Slot[] };
type Invitation = {
  leadName: string;
  meetingTypeKey: string;
  meetingTypeName: string;
  durationMinutes: number;
  extensionMinutes: number;
  isUsed: boolean;
  expiresAt: string | null;
  days: DaySlots[];
};
type Booked = { id: string; startsAt: string; durationMinutes: number; meetingTypeName: string; status: string };

const TZ = "America/Mexico_City";
const WEEKDAYS = ["Lu", "Ma", "Mi", "Ju", "Vi", "Sá", "Do"];
const MONTHS = ["enero", "febrero", "marzo", "abril", "mayo", "junio", "julio", "agosto", "septiembre", "octubre", "noviembre", "diciembre"];

const timeLabel = (iso: string) =>
  new Date(iso).toLocaleTimeString("es-MX", { hour: "2-digit", minute: "2-digit", timeZone: TZ });

const fullLabel = (iso: string) =>
  new Date(iso).toLocaleString("es-MX", { weekday: "long", day: "numeric", month: "long", hour: "2-digit", minute: "2-digit", timeZone: TZ });

const dayKey = (year: number, month: number, day: number) =>
  `${year}-${String(month + 1).padStart(2, "0")}-${String(day).padStart(2, "0")}`;

export default function AgendarPage() {
  const params = useParams<{ token: string }>();
  const token = params.token;
  const [invitation, setInvitation] = useState<Invitation | null>(null);
  const [error, setError] = useState<string | null>(null);
  const [selectedDate, setSelectedDate] = useState<string | null>(null);
  const [selectedSlot, setSelectedSlot] = useState<string | null>(null);
  const [monthIndex, setMonthIndex] = useState(0);
  const [extend, setExtend] = useState(false);
  const [name, setName] = useState("");
  const [email, setEmail] = useState("");
  const [phone, setPhone] = useState("");
  const [sending, setSending] = useState(false);
  const [booked, setBooked] = useState<Booked | null>(null);

  const availability = useMemo(
    () => new Map((invitation?.days ?? []).map((d) => [d.date, d.slots])),
    [invitation],
  );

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

  const currentMonth = months[Math.min(monthIndex, months.length - 1)];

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

  useEffect(() => {
    let cancelled = false;
    (async () => {
      const res = await fetch(`/api/public/meetings/${encodeURIComponent(token)}`);
      if (cancelled) return;
      if (!res.ok) {
        const body = (await res.json().catch(() => null)) as { code?: string } | null;
        setError(body?.code ?? "request_failed");
        return;
      }
      setInvitation((await res.json()) as Invitation);
    })();
    return () => { cancelled = true; };
  }, [token]);

  async function book() {
    if (!selectedSlot) return;
    setSending(true);
    try {
      const res = await fetch(`/api/public/meetings/${encodeURIComponent(token)}/book`, {
        method: "POST",
        headers: { "Content-Type": "application/json" },
        body: JSON.stringify({ name, email, phone: phone || null, startsAt: selectedSlot, extend }),
      });
      if (!res.ok) {
        const body = (await res.json().catch(() => null)) as { code?: string } | null;
        throw new Error(body?.code ?? "request_failed");
      }
      setBooked((await res.json()) as Booked);
    } catch (err) {
      setError((err as Error).message);
    } finally {
      setSending(false);
    }
  }

  const errorMessage = error === "meeting_invitation_not_found" ? "Este enlace de agendamiento no existe o fue eliminado."
    : error === "meeting_invitation_expired" ? "Este enlace de agendamiento ya expiró. Pide uno nuevo a GELYX Labs."
    : error === "meeting_invitation_used" ? "Esta reunión ya fue agendada con este enlace."
    : error === "meeting_slot_unavailable" ? "Ese horario ya no está disponible. Elige otro."
    : error;

  return (
    <main className="mx-auto min-h-screen max-w-4xl px-6 py-16">
      <p className="text-sm uppercase tracking-widest text-[var(--brand-cyan, #0ea5e9)]">GELYX Labs</p>
      <h1 className="mt-2 font-heading text-3xl font-bold">Agenda tu reunión</h1>

      {errorMessage && <div className="mt-6 rounded-xl border border-red-300 bg-red-50 p-4 text-sm text-red-800">{errorMessage}</div>}

      {!invitation && !errorMessage && <p className="mt-6 text-sm text-muted-foreground">Cargando horarios…</p>}

      {booked ? (
        <div className="mt-8 rounded-2xl border border-border p-6">
          <h2 className="font-heading text-xl font-semibold">¡Reunión confirmada!</h2>
          <p className="mt-2 text-sm text-muted-foreground">
            {booked.meetingTypeName} · <span className="capitalize">{fullLabel(booked.startsAt)}</span> ({booked.durationMinutes} min)
          </p>
          <p className="mt-2 text-sm text-muted-foreground">
            Te enviamos la confirmación por correo con el evento (.ics) para agregarlo a tu calendario y un enlace para reprogramar o cancelar.
          </p>
        </div>
      ) : invitation ? (
        invitation.isUsed ? (
          <div className="mt-8 rounded-2xl border border-border p-6 text-sm text-muted-foreground">
            Esta reunión ya fue agendada con este enlace. Si necesitas otra, escríbenos a gelyxlabs@gmail.com.
          </div>
        ) : (
          <div className="mt-8 space-y-6">
            <div className="rounded-2xl border border-border p-6">
              <p className="text-sm text-muted-foreground">Hola {invitation.leadName}, elige día y hora:</p>
              <p className="mt-1 font-medium">{invitation.meetingTypeName} · {invitation.durationMinutes} min{invitation.extensionMinutes > 0 ? ` (opción a extender ${invitation.extensionMinutes} min)` : ""}</p>
              {invitation.expiresAt && (
                <p className="mt-1 text-xs text-muted-foreground">Enlace válido hasta {new Date(invitation.expiresAt).toLocaleDateString("es-MX")}.</p>
              )}
              <p className="mt-1 text-xs text-muted-foreground">Lunes a sábado · 8:00 a 22:00 (hora de Ciudad de México). Los horarios ya reservados no se muestran.</p>
            </div>

            {availability.size === 0 ? (
              <p className="text-sm text-muted-foreground">No hay horarios disponibles por el momento. Escríbenos a gelyxlabs@gmail.com.</p>
            ) : (
              <div className="grid gap-6 md:grid-cols-2">
                <div className="rounded-2xl border border-border p-5">
                  <div className="flex items-center justify-between">
                    <button type="button" aria-label="Mes anterior" onClick={() => setMonthIndex((i) => Math.max(0, i - 1))} disabled={monthIndex === 0}
                      className="rounded-full px-2 py-1 text-muted-foreground transition hover:bg-muted disabled:opacity-30">‹</button>
                    <p className="font-heading text-sm font-semibold capitalize">
                      {currentMonth ? `${MONTHS[currentMonth.month]} ${currentMonth.year}` : ""}
                    </p>
                    <button type="button" aria-label="Mes siguiente" onClick={() => setMonthIndex((i) => Math.min(months.length - 1, i + 1))} disabled={monthIndex >= months.length - 1}
                      className="rounded-full px-2 py-1 text-muted-foreground transition hover:bg-muted disabled:opacity-30">›</button>
                  </div>
                  <div className="mt-4 grid grid-cols-7 gap-1 text-center text-xs text-muted-foreground">
                    {WEEKDAYS.map((d) => <span key={d} className="py-1">{d}</span>)}
                  </div>
                  <div className="mt-1 grid grid-cols-7 gap-1">
                    {grid.map((day, index) => {
                      if (day === null || !currentMonth) return <span key={`empty-${index}`} />;
                      const key = dayKey(currentMonth.year, currentMonth.month, day);
                      const slots = availability.get(key);
                      const enabled = !!slots && slots.length > 0;
                      const isSelected = selectedDate === key;
                      return (
                        <button key={key} type="button" disabled={!enabled} onClick={() => { setSelectedDate(key); setSelectedSlot(null); }}
                          className={`aspect-square rounded-lg text-sm transition ${isSelected ? "bg-[var(--brand-gradient)] font-semibold text-white" : enabled ? "bg-[var(--brand-cyan)]/10 text-foreground hover:bg-[var(--brand-cyan)]/20" : "text-muted-foreground/40"}`}>
                          {day}
                        </button>
                      );
                    })}
                  </div>
                  <p className="mt-4 text-xs text-muted-foreground">Los días resaltados tienen horarios disponibles.</p>
                </div>

                <div className="rounded-2xl border border-border p-5">
                  <p className="font-heading text-sm font-semibold capitalize">
                    {selectedDate ? new Date(`${selectedDate}T12:00:00-06:00`).toLocaleDateString("es-MX", { weekday: "long", day: "numeric", month: "long", timeZone: TZ }) : "Selecciona un día"}
                  </p>
                  {selectedDate && daySlots.length > 0 ? (
                    <div className="mt-4 flex flex-wrap gap-2">
                      {daySlots.map((slot) => (
                        <button key={slot.startsAt} type="button" onClick={() => setSelectedSlot(slot.startsAt)}
                          className={`rounded-full border px-3 py-1.5 text-sm transition ${selectedSlot === slot.startsAt ? "border-transparent bg-[var(--brand-gradient)] text-white" : "border-border hover:bg-muted"}`}>
                          {timeLabel(slot.startsAt)}
                        </button>
                      ))}
                    </div>
                  ) : (
                    <p className="mt-4 text-sm text-muted-foreground">{selectedDate ? "Sin horarios disponibles este día." : "Elige un día del calendario para ver los horarios."}</p>
                  )}
                </div>
              </div>
            )}

            {selectedSlot && (
              <div className="space-y-3 rounded-2xl border border-border p-6">
                <h2 className="font-heading text-lg font-semibold">Confirma tus datos</h2>
                <p className="text-sm text-muted-foreground capitalize">{fullLabel(selectedSlot)} (hora de Ciudad de México)</p>
                <Input placeholder="Nombre completo" value={name} onChange={(e) => setName(e.target.value)} />
                <Input type="email" placeholder="Correo electrónico" value={email} onChange={(e) => setEmail(e.target.value)} />
                <Input placeholder="Teléfono / WhatsApp (opcional)" value={phone} onChange={(e) => setPhone(e.target.value)} />
                {invitation.extensionMinutes > 0 && (
                  <label className="flex items-center gap-2 text-sm text-muted-foreground">
                    <input type="checkbox" checked={extend} onChange={(e) => setExtend(e.target.checked)} className="h-4 w-4 rounded border-input" />
                    Extender {invitation.extensionMinutes} min más (sujeto a disponibilidad)
                  </label>
                )}
                <Button onClick={book} disabled={sending || !name.trim() || !email.trim()}>
                  {sending ? "Agendando…" : "Confirmar reunión"}
                </Button>
              </div>
            )}
          </div>
        )
      ) : null}
    </main>
  );
}
