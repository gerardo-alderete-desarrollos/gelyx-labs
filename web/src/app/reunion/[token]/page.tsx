"use client";

import { useEffect, useState } from "react";
import { useParams } from "next/navigation";
import { Button } from "@/components/ui/button";
import { BookingCalendar, type CalendarDay } from "@/features/meetings/components/booking-calendar";
import { LanguageToggle, usePublicLang, type PublicLang } from "@/features/public-i18n/use-public-lang";

type PublicMeeting = {
  meetingTypeName: string;
  startsAt: string;
  durationMinutes: number;
  status: string;
  canChange: boolean;
  changeDeadline: string | null;
  meetingLink: string | null;
  availableDays: CalendarDay[];
};

const TZ = "America/Mexico_City";

const T: Record<PublicLang, Record<string, string>> = {
  es: {
    title: "Tu reunión",
    duration: "{min} min, hora de Ciudad de México",
    cancelled: "Esta reunión fue cancelada.",
    tooLate: "Ya no se puede cancelar ni reprogramar (solo hasta 1 hora antes de la reunión).",
    reschedule: "Reprogramar",
    rescheduleHint: "Elige un nuevo horario disponible:",
    confirmSlot: "Confirmar nuevo horario",
    saving: "Guardando…",
    cancel: "Cancelar",
    cancelHint: "Si no puedes asistir, cancela para liberar el horario.",
    cancelMeeting: "Cancelar reunión",
    cancelConfirm: "¿Seguro que quieres cancelar la reunión?",
    notFound: "No encontramos esta reunión.",
    tooLateError: "Ya no se puede cambiar: faltan menos de 60 minutos para la reunión.",
    alreadyCancelled: "Esta reunión ya fue cancelada.",
    slotUnavailable: "Ese horario ya no está disponible, elige otro.",
  },
  en: {
    title: "Your meeting",
    duration: "{min} min, Mexico City time",
    cancelled: "This meeting was cancelled.",
    tooLate: "This meeting can no longer be cancelled or rescheduled (only up to 1 hour before).",
    reschedule: "Reschedule",
    rescheduleHint: "Pick a new available time:",
    confirmSlot: "Confirm new time",
    saving: "Saving…",
    cancel: "Cancel",
    cancelHint: "If you cannot attend, cancel to free the slot.",
    cancelMeeting: "Cancel meeting",
    cancelConfirm: "Are you sure you want to cancel the meeting?",
    notFound: "We could not find this meeting.",
    tooLateError: "It can no longer be changed: less than 60 minutes before the meeting.",
    alreadyCancelled: "This meeting was already cancelled.",
    slotUnavailable: "That time is no longer available, pick another one.",
  },
};

const fill = (template: string, values: Record<string, string>) =>
  Object.entries(values).reduce((text, [key, value]) => text.replace(`{${key}}`, value), template);

export default function ReunionPage() {
  const params = useParams<{ token: string }>();
  const token = params.token;
  const [lang, setLang] = usePublicLang();
  const t = T[lang];
  const [meeting, setMeeting] = useState<PublicMeeting | null>(null);
  const [error, setError] = useState<string | null>(null);
  const [selectedDate, setSelectedDate] = useState<string | null>(null);
  const [slot, setSlot] = useState<string | null>(null);
  const [busy, setBusy] = useState(false);

  const fullLabel = (iso: string) =>
    new Date(iso).toLocaleString(lang === "en" ? "en-US" : "es-MX", { weekday: "long", day: "numeric", month: "long", hour: "2-digit", minute: "2-digit", timeZone: TZ });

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
    if (action === "cancel" && !window.confirm(t.cancelConfirm)) return;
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
      setSelectedDate(null);
    } catch (err) {
      setError((err as Error).message);
    } finally {
      setBusy(false);
    }
  }

  const errorMessage = error === "meeting_not_found" ? t.notFound
    : error === "meeting_change_too_late" ? t.tooLateError
    : error === "meeting_cancelled" ? t.alreadyCancelled
    : error === "meeting_slot_unavailable" ? t.slotUnavailable
    : error;

  return (
    <main lang={lang} className="mx-auto min-h-screen max-w-4xl px-6 py-16">
      <LanguageToggle lang={lang} onChange={setLang} />
      <p className="text-sm uppercase tracking-widest text-[var(--brand-cyan, #0ea5e9)]">GELYX Labs</p>
      <h1 className="mt-2 font-heading text-3xl font-bold">{t.title}</h1>
      {errorMessage && <div role="alert" className="mt-6 rounded-xl border border-red-300 bg-red-50 p-4 text-sm text-red-800">{errorMessage}</div>}

      {meeting && (
        <div className="mt-8 space-y-6">
          <div className="rounded-2xl border border-border p-6">
            <p className="font-medium">{meeting.meetingTypeName}</p>
            <p className="mt-1 text-sm capitalize text-muted-foreground">{fullLabel(meeting.startsAt)} ({fill(t.duration, { min: String(meeting.durationMinutes) })})</p>
            {meeting.meetingLink && <p className="mt-2 text-sm"><a className="text-[var(--brand-cyan)] underline" href={meeting.meetingLink}>{meeting.meetingLink}</a></p>}
            {meeting.status === "cancelled" && <p className="mt-3 rounded-lg bg-red-50 p-3 text-sm text-red-800">{t.cancelled}</p>}
            {meeting.status === "confirmed" && !meeting.canChange && (
              <p className="mt-3 rounded-lg bg-amber-50 p-3 text-sm text-amber-800">{t.tooLate}</p>
            )}
          </div>

          {meeting.canChange && (
            <>
              <div className="rounded-2xl border border-border p-6">
                <h2 className="font-heading text-lg font-semibold">{t.reschedule}</h2>
                <p className="mb-4 mt-1 text-sm text-muted-foreground">{t.rescheduleHint}</p>
                <BookingCalendar
                  days={meeting.availableDays}
                  selectedDate={selectedDate}
                  selectedSlot={slot}
                  onSelectDay={(date) => { setSelectedDate(date); setSlot(null); }}
                  onSelectSlot={setSlot}
                />
                <div className="mt-4">
                  <Button disabled={!slot || busy} onClick={() => act("reschedule")}>{busy ? t.saving : t.confirmSlot}</Button>
                </div>
              </div>

              <div className="rounded-2xl border border-border p-6">
                <h2 className="font-heading text-lg font-semibold">{t.cancel}</h2>
                <p className="mt-1 text-sm text-muted-foreground">{t.cancelHint}</p>
                <div className="mt-3">
                  <Button variant="outline" disabled={busy} onClick={() => act("cancel")}>{t.cancelMeeting}</Button>
                </div>
              </div>
            </>
          )}
        </div>
      )}
    </main>
  );
}
