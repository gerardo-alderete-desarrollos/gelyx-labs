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

const dayLabel = (date: string) =>
  new Date(`${date}T12:00:00-06:00`).toLocaleDateString("es-MX", { weekday: "long", day: "numeric", month: "long", timeZone: TZ });

const timeLabel = (iso: string) =>
  new Date(iso).toLocaleTimeString("es-MX", { hour: "2-digit", minute: "2-digit", timeZone: TZ });

const fullLabel = (iso: string) =>
  new Date(iso).toLocaleString("es-MX", { weekday: "long", day: "numeric", month: "long", hour: "2-digit", minute: "2-digit", timeZone: TZ });

export default function AgendarPage() {
  const params = useParams<{ token: string }>();
  const token = params.token;
  const [invitation, setInvitation] = useState<Invitation | null>(null);
  const [error, setError] = useState<string | null>(null);
  const [selectedSlot, setSelectedSlot] = useState<string | null>(null);
  const [extend, setExtend] = useState(false);
  const [name, setName] = useState("");
  const [email, setEmail] = useState("");
  const [phone, setPhone] = useState("");
  const [sending, setSending] = useState(false);
  const [booked, setBooked] = useState<Booked | null>(null);

  const activeDay = useMemo(
    () => invitation?.days.find((d) => d.slots.some((s) => s.startsAt === selectedSlot)) ?? null,
    [invitation, selectedSlot],
  );

  useEffect(() => {
    fetch(`/api/public/meetings/${encodeURIComponent(token)}`)
      .then(async (res) => {
        if (!res.ok) {
          const body = (await res.json().catch(() => null)) as { code?: string } | null;
          throw new Error(body?.code ?? "request_failed");
        }
        return res.json() as Promise<Invitation>;
      })
      .then(setInvitation)
      .catch((err: Error) => setError(err.message));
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
    <main className="mx-auto min-h-screen max-w-3xl px-6 py-16">
      <p className="text-sm uppercase tracking-widest text-[var(--brand-cyan, #0ea5e9)]">GELYX Labs</p>
      <h1 className="mt-2 font-heading text-3xl font-bold">Agenda tu reunión</h1>

      {errorMessage && <div className="mt-6 rounded-xl border border-red-300 bg-red-50 p-4 text-sm text-red-800">{errorMessage}</div>}

      {!invitation && !errorMessage && <p className="mt-6 text-sm text-muted-foreground">Cargando horarios…</p>}

      {booked ? (
        <div className="mt-8 rounded-2xl border border-border p-6">
          <h2 className="font-heading text-xl font-semibold">¡Reunión confirmada!</h2>
          <p className="mt-2 text-sm text-muted-foreground">
            {booked.meetingTypeName} · {fullLabel(booked.startsAt)} ({booked.durationMinutes} min)
          </p>
          <p className="mt-2 text-sm text-muted-foreground">
            Te enviamos la confirmación por correo con el evento (.ics) para agregarlo a tu calendario.
          </p>
        </div>
      ) : invitation ? (
        invitation.isUsed ? (
          <div className="mt-8 rounded-2xl border border-border p-6 text-sm text-muted-foreground">
            Esta reunión ya fue agendada con este enlace. Si necesitas otra, escríbenos a gelyxlabs@gmail.com.
          </div>
        ) : (
          <div className="mt-8 space-y-8">
            <div className="rounded-2xl border border-border p-6">
              <p className="text-sm text-muted-foreground">Hola {invitation.leadName}, elige día y hora:</p>
              <p className="mt-1 font-medium">{invitation.meetingTypeName} · {invitation.durationMinutes} min</p>
              {invitation.expiresAt && (
                <p className="mt-1 text-xs text-muted-foreground">Enlace válido hasta {new Date(invitation.expiresAt).toLocaleDateString("es-MX")}.</p>
              )}
            </div>

            <div className="space-y-4">
              {invitation.days.map((day) => (
                <div key={day.date}>
                  <p className="text-sm font-medium capitalize">{dayLabel(day.date)}</p>
                  <div className="mt-2 flex flex-wrap gap-2">
                    {day.slots.map((slot) => (
                      <button key={slot.startsAt} type="button" onClick={() => setSelectedSlot(slot.startsAt)}
                        className={`rounded-full border px-3 py-1.5 text-sm transition ${selectedSlot === slot.startsAt ? "border-transparent bg-[var(--brand-gradient)] text-white" : "border-border hover:bg-muted"}`}>
                        {timeLabel(slot.startsAt)}
                      </button>
                    ))}
                  </div>
                </div>
              ))}
              {invitation.days.length === 0 && (
                <p className="text-sm text-muted-foreground">No hay horarios disponibles por el momento. Escríbenos a gelyxlabs@gmail.com.</p>
              )}
            </div>

            {selectedSlot && (
              <div className="space-y-3 rounded-2xl border border-border p-6">
                <h2 className="font-heading text-lg font-semibold">Confirma tus datos</h2>
                {activeDay && <p className="text-sm text-muted-foreground capitalize">{fullLabel(selectedSlot)} (hora de Ciudad de México)</p>}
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
