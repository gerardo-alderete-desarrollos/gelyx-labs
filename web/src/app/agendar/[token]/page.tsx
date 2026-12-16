"use client";

import { useEffect, useState } from "react";
import { useParams } from "next/navigation";
import { Button } from "@/components/ui/button";
import { Input } from "@/components/ui/input";
import { BookingCalendar, type CalendarDay } from "@/features/meetings/components/booking-calendar";
import { LanguageToggle, usePublicLang, type PublicLang } from "@/features/public-i18n/use-public-lang";

type Invitation = {
  leadName: string;
  leadEmail: string | null;
  leadPhone: string | null;
  meetingTypeKey: string;
  meetingTypeName: string;
  durationMinutes: number;
  extensionMinutes: number;
  isUsed: boolean;
  expiresAt: string | null;
  days: CalendarDay[];
};
type Booked = { id: string; startsAt: string; durationMinutes: number; meetingTypeName: string; status: string };

const TZ = "America/Mexico_City";

const T: Record<PublicLang, Record<string, string>> = {
  es: {
    title: "Agenda tu reunión",
    loading: "Cargando horarios…",
    confirmed: "¡Reunión confirmada!",
    confirmNote: "Te enviamos la confirmación por correo con el evento (.ics) para agregarlo a tu calendario y un enlace para reprogramar o cancelar.",
    alreadyUsed: "Esta reunión ya fue agendada con este enlace. Si necesitas otra, escríbenos a gelyxlabs@gmail.com.",
    hello: "Hola {name}, elige día y hora:",
    validUntil: "Enlace válido hasta {date}.",
    scheduleNote: "Lunes a sábado · 8:00 a 22:00 (hora de Ciudad de México). Los horarios ya reservados no se muestran.",
    extension: " (opción a extender {min} min)",
    duration: "{min} min",
    confirmData: "Confirma tus datos",
    timeNote: "(hora de Ciudad de México)",
    name: "Nombre completo",
    email: "Correo electrónico",
    phone: "Teléfono / WhatsApp (opcional)",
    extend: "Extender {min} min más (sujeto a disponibilidad)",
    booking: "Agendando…",
    book: "Confirmar reunión",
    privacyPrefix: "He leído y acepto el ",
    privacySuffix: ".",
    notFound: "Este enlace de agendamiento no existe o fue eliminado.",
    expired: "Este enlace de agendamiento ya expiró. Pide uno nuevo a GELYX Labs.",
    used: "Esta reunión ya fue agendada con este enlace.",
    slotUnavailable: "Ese horario ya no está disponible. Elige otro.",
    genericError: "No se pudo completar la solicitud. Intenta de nuevo.",
  },
  en: {
    title: "Schedule your meeting",
    loading: "Loading availability…",
    confirmed: "Meeting confirmed!",
    confirmNote: "We sent you a confirmation email with the event (.ics) to add it to your calendar and a link to reschedule or cancel.",
    alreadyUsed: "This meeting was already booked with this link. If you need another one, write to gelyxlabs@gmail.com.",
    hello: "Hi {name}, pick a day and time:",
    validUntil: "Link valid until {date}.",
    scheduleNote: "Monday to Saturday · 8:00 to 22:00 (Mexico City time). Slots already booked are not shown.",
    extension: " (option to extend {min} min)",
    duration: "{min} min",
    confirmData: "Confirm your details",
    timeNote: "(Mexico City time)",
    name: "Full name",
    email: "Email address",
    phone: "Phone / WhatsApp (optional)",
    extend: "Extend {min} min more (subject to availability)",
    booking: "Booking…",
    book: "Confirm meeting",
    privacyPrefix: "I have read and accept the ",
    privacySuffix: ".",
    notFound: "This scheduling link does not exist or was removed.",
    expired: "This scheduling link has expired. Ask GELYX Labs for a new one.",
    used: "This meeting was already booked with this link.",
    slotUnavailable: "That time is no longer available. Pick another one.",
    genericError: "The request could not be completed. Please try again.",
  },
};

const fill = (template: string, values: Record<string, string>) =>
  Object.entries(values).reduce((text, [key, value]) => text.replace(`{${key}}`, value), template);

export default function AgendarPage() {
  const params = useParams<{ token: string }>();
  const token = params.token;
  const [lang, setLang] = usePublicLang();
  const t = T[lang];
  const [invitation, setInvitation] = useState<Invitation | null>(null);
  const [error, setError] = useState<string | null>(null);
  const [selectedDate, setSelectedDate] = useState<string | null>(null);
  const [selectedSlot, setSelectedSlot] = useState<string | null>(null);
  const [extend, setExtend] = useState(false);
  const [privacy, setPrivacy] = useState(false);
  const [name, setName] = useState("");
  const [email, setEmail] = useState("");
  const [phone, setPhone] = useState("");
  const [sending, setSending] = useState(false);
  const [booked, setBooked] = useState<Booked | null>(null);

  const fullLabel = (iso: string) =>
    new Date(iso).toLocaleString(lang === "en" ? "en-US" : "es-MX", { weekday: "long", day: "numeric", month: "long", hour: "2-digit", minute: "2-digit", timeZone: TZ });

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
      const data = (await res.json()) as Invitation;
      setInvitation(data);
      // Prefill the confirmation form with the lead data; every field stays editable.
      setName(data.leadName ?? "");
      setEmail(data.leadEmail ?? "");
      setPhone(data.leadPhone ?? "");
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
        body: JSON.stringify({ name, email, phone: phone || null, startsAt: selectedSlot, extend, privacyAccepted: privacy }),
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

  const errorMessage = error === "meeting_invitation_not_found" ? t.notFound
    : error === "meeting_invitation_expired" ? t.expired
    : error === "meeting_invitation_used" ? t.used
    : error === "meeting_slot_unavailable" ? t.slotUnavailable
    : t.genericError;

  return (
    <main lang={lang} className="mx-auto min-h-screen max-w-4xl px-6 py-16">
      <LanguageToggle lang={lang} onChange={setLang} />
      <p className="text-sm uppercase tracking-widest text-[var(--brand-cyan, #0ea5e9)]">GELYX Labs</p>
      <h1 className="mt-2 font-heading text-3xl font-bold">{t.title}</h1>

      {errorMessage && <div role="alert" className="mt-6 rounded-xl border border-red-300 bg-red-50 p-4 text-sm text-red-800">{errorMessage}</div>}
      {!invitation && !errorMessage && <p className="mt-6 text-sm text-muted-foreground">{t.loading}</p>}

      {booked ? (
        <div className="mt-8 rounded-2xl border border-border p-6">
          <h2 className="font-heading text-xl font-semibold">{t.confirmed}</h2>
          <p className="mt-2 text-sm text-muted-foreground">
            {booked.meetingTypeName} · <span className="capitalize">{fullLabel(booked.startsAt)}</span> ({fill(t.duration, { min: String(booked.durationMinutes) })})
          </p>
          <p className="mt-2 text-sm text-muted-foreground">{t.confirmNote}</p>
        </div>
      ) : invitation ? (
        invitation.isUsed ? (
          <div className="mt-8 rounded-2xl border border-border p-6 text-sm text-muted-foreground">{t.alreadyUsed}</div>
        ) : (
          <div className="mt-8 space-y-6">
            <div className="rounded-2xl border border-border p-6">
              <p className="text-sm text-muted-foreground">{fill(t.hello, { name: invitation.leadName })}</p>
              <p className="mt-1 font-medium">
                {invitation.meetingTypeName} · {fill(t.duration, { min: String(invitation.durationMinutes) })}
                {invitation.extensionMinutes > 0 ? fill(t.extension, { min: String(invitation.extensionMinutes) }) : ""}
              </p>
              {invitation.expiresAt && (
                <p className="mt-1 text-xs text-muted-foreground">{fill(t.validUntil, { date: new Date(invitation.expiresAt).toLocaleDateString(lang === "en" ? "en-US" : "es-MX") })}</p>
              )}
              <p className="mt-1 text-xs text-muted-foreground">{t.scheduleNote}</p>
            </div>

            <BookingCalendar
              days={invitation.days}
              lang={lang}
              selectedDate={selectedDate}
              selectedSlot={selectedSlot}
              onSelectDay={(date) => { setSelectedDate(date); setSelectedSlot(null); }}
              onSelectSlot={setSelectedSlot}
            />

            {selectedSlot && (
              <div className="space-y-3 rounded-2xl border border-border p-6">
                <h2 className="font-heading text-lg font-semibold">{t.confirmData}</h2>
                <p className="text-sm text-muted-foreground capitalize">{fullLabel(selectedSlot)} {t.timeNote}</p>
                <Input aria-label={t.name} placeholder={t.name} value={name} onChange={(e) => setName(e.target.value)} />
                <Input aria-label={t.email} type="email" placeholder={t.email} value={email} onChange={(e) => setEmail(e.target.value)} />
                <Input aria-label={t.phone} placeholder={t.phone} value={phone} onChange={(e) => setPhone(e.target.value)} />
                {invitation.extensionMinutes > 0 && (
                  <label className="flex items-center gap-2 text-sm text-muted-foreground">
                    <input type="checkbox" checked={extend} onChange={(e) => setExtend(e.target.checked)} className="h-4 w-4 rounded border-input" />
                    {fill(t.extend, { min: String(invitation.extensionMinutes) })}
                  </label>
                )}
                <label className="flex items-start gap-2 text-sm text-muted-foreground">
                  <input type="checkbox" checked={privacy} onChange={(e) => setPrivacy(e.target.checked)} className="mt-0.5 h-4 w-4 rounded border-input" />
                  <span>
                    {t.privacyPrefix}
                    <a href="/privacidad" className="text-[var(--brand-cyan)] underline" target="_blank" rel="noreferrer">
                      {lang === "en" ? "privacy notice" : "aviso de privacidad"}
                    </a>
                    {t.privacySuffix}
                  </span>
                </label>
                <Button onClick={book} disabled={sending || !name.trim() || !email.trim() || !privacy}>
                  {sending ? t.booking : t.book}
                </Button>
              </div>
            )}
          </div>
        )
      ) : null}
    </main>
  );
}
