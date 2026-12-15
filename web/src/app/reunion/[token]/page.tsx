"use client";

import { useEffect, useState } from "react";
import { useParams } from "next/navigation";
import { Button } from "@/components/ui/button";

type Slot = { startsAt: string; availableAdvisors: number };
type DaySlots = { date: string; slots: Slot[] };
type PublicMeeting = {
  meetingTypeName: string;
  startsAt: string;
  durationMinutes: number;
  status: string;
  canChange: boolean;
  changeDeadline: string | null;
  meetingLink: string | null;
  availableDays: DaySlots[];
};

const TZ = "America/Mexico_City";
const fullLabel = (iso: string) =>
  new Date(iso).toLocaleString("es-MX", { weekday: "long", day: "numeric", month: "long", hour: "2-digit", minute: "2-digit", timeZone: TZ });
const dayLabel = (date: string) =>
  new Date(`${date}T12:00:00-06:00`).toLocaleDateString("es-MX", { weekday: "long", day: "numeric", month: "long", timeZone: TZ });
const timeLabel = (iso: string) =>
  new Date(iso).toLocaleTimeString("es-MX", { hour: "2-digit", minute: "2-digit", timeZone: TZ });

export default function ReunionPage() {
  const params = useParams<{ token: string }>();
  const token = params.token;
  const [meeting, setMeeting] = useState<PublicMeeting | null>(null);
  const [error, setError] = useState<string | null>(null);
  const [slot, setSlot] = useState<string | null>(null);
  const [busy, setBusy] = useState(false);

  useEffect(() => {
    let cancelled = false;
    (async () => {
      const res = await fetch(`/api/public/meetings/booking/${encodeURIComponent(token)}`);
      if (cancelled) return;
      if (!res.ok) {
        const body = (await res.json().catch(() => null)) as { code?: string } | null;
        setError(body?.code ?? "request_failed");
        return;
      }
      setMeeting((await res.json()) as PublicMeeting);
    })();
    return () => { cancelled = true; };
  }, [token]);

  async function act(action: "cancel" | "reschedule") {
    if (action === "cancel" && !window.confirm("¿Seguro que quieres cancelar la reunión?")) return;
    setBusy(true);
    try {
      const res = await fetch(`/api/public/meetings/booking/${encodeURIComponent(token)}/${action}`, {
        method: "POST",
        headers: { "Content-Type": "application/json" },
        body: action === "reschedule" ? JSON.stringify({ startsAt: slot }) : undefined,
      });
      if (!res.ok) {
        const body = (await res.json().catch(() => null)) as { code?: string } | null;
        throw new Error(body?.code ?? "request_failed");
      }
      setMeeting((await res.json()) as PublicMeeting);
      setSlot(null);
    } catch (err) {
      setError((err as Error).message);
    } finally {
      setBusy(false);
    }
  }

  const errorMessage = error === "meeting_not_found" ? "No encontramos esta reunión."
    : error === "meeting_change_too_late" ? "Ya no se puede cambiar: faltan menos de 60 minutos para la reunión."
    : error === "meeting_cancelled" ? "Esta reunión ya fue cancelada."
    : error === "meeting_slot_unavailable" ? "Ese horario ya no está disponible, elige otro."
    : error;

  return (
    <main className="mx-auto min-h-screen max-w-3xl px-6 py-16">
      <p className="text-sm uppercase tracking-widest text-[var(--brand-cyan, #0ea5e9)]">GELYX Labs</p>
      <h1 className="mt-2 font-heading text-3xl font-bold">Tu reunión</h1>
      {errorMessage && <div className="mt-6 rounded-xl border border-red-300 bg-red-50 p-4 text-sm text-red-800">{errorMessage}</div>}

      {meeting && (
        <div className="mt-8 space-y-6">
          <div className="rounded-2xl border border-border p-6">
            <p className="font-medium">{meeting.meetingTypeName}</p>
            <p className="mt-1 text-sm text-muted-foreground capitalize">{fullLabel(meeting.startsAt)} ({meeting.durationMinutes} min, hora de Ciudad de México)</p>
            {meeting.meetingLink && <p className="mt-2 text-sm"><a className="text-[var(--brand-cyan)] underline" href={meeting.meetingLink}>{meeting.meetingLink}</a></p>}
            {meeting.status === "cancelled" && <p className="mt-3 rounded-lg bg-red-50 p-3 text-sm text-red-800">Esta reunión fue cancelada.</p>}
            {meeting.status === "confirmed" && !meeting.canChange && (
              <p className="mt-3 rounded-lg bg-amber-50 p-3 text-sm text-amber-800">
                Ya no se puede cancelar ni reprogramar (solo hasta 1 hora antes de la reunión).
              </p>
            )}
          </div>

          {meeting.canChange && (
            <>
              <div className="rounded-2xl border border-border p-6">
                <h2 className="font-heading text-lg font-semibold">Reprogramar</h2>
                <p className="mt-1 text-sm text-muted-foreground">Elige un nuevo horario disponible:</p>
                <div className="mt-4 space-y-4">
                  {meeting.availableDays.map((day) => (
                    <div key={day.date}>
                      <p className="text-sm font-medium capitalize">{dayLabel(day.date)}</p>
                      <div className="mt-2 flex flex-wrap gap-2">
                        {day.slots.map((s) => (
                          <button key={s.startsAt} type="button" onClick={() => setSlot(s.startsAt)}
                            className={`rounded-full border px-3 py-1.5 text-sm transition ${slot === s.startsAt ? "border-transparent bg-[var(--brand-gradient)] text-white" : "border-border hover:bg-muted"}`}>
                            {timeLabel(s.startsAt)}
                          </button>
                        ))}
                      </div>
                    </div>
                  ))}
                  {meeting.availableDays.length === 0 && <p className="text-sm text-muted-foreground">No hay horarios disponibles por ahora. Escríbenos a gelyxlabs@gmail.com.</p>}
                </div>
                <div className="mt-4">
                  <Button disabled={!slot || busy} onClick={() => act("reschedule")}>{busy ? "Guardando…" : "Confirmar nuevo horario"}</Button>
                </div>
              </div>

              <div className="rounded-2xl border border-border p-6">
                <h2 className="font-heading text-lg font-semibold">Cancelar</h2>
                <p className="mt-1 text-sm text-muted-foreground">Si no puedes asistir, cancela para liberar el horario.</p>
                <div className="mt-3">
                  <Button variant="outline" disabled={busy} onClick={() => act("cancel")}>Cancelar reunión</Button>
                </div>
              </div>
            </>
          )}
        </div>
      )}
    </main>
  );
}
