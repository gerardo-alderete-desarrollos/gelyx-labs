"use client";

import { useEffect, useState } from "react";
import { Button } from "@/components/ui/button";
import { Input } from "@/components/ui/input";
import { notificationTopic, onNotification } from "@/features/notifications/live-events";
import { notify } from "@/lib/notify";
import { MeetingsCalendar } from "./meetings-calendar";

type Lead = { id: string; name: string; email: string; respondedAt?: string | null };
type MeetingType = { key: string; name: string; durationMinutes: number; extensionMinutes: number; requiresSupportPlan: boolean };
type Meeting = { id: string; meetingTypeKey: string; startsAt: string; durationMinutes: number; status: string; attendeeName: string; attendeeEmail: string; attendeePhone?: string | null };
type Holiday = { id: string; date: string; name: string; isBridge: boolean };
type Advisor = { id: string; name: string; email: string; calendarId?: string | null; isActive: boolean; userId?: string | null; userEmail?: string | null };
type Eligibility = { meetingTypeKey: string; name: string; durationMinutes: number; isEligible: boolean; reason: string | null };

const TZ = "America/Mexico_City";
const fmtDateTime = (iso: string) =>
  new Date(iso).toLocaleString("es-MX", { dateStyle: "medium", timeStyle: "short", timeZone: TZ });

async function getJson<T>(path: string): Promise<T | null> {
  const res = await fetch(path);
  return res.ok ? ((await res.json()) as T) : null;
}

export function MeetingsPage() {
  const [leads, setLeads] = useState<Lead[]>([]);
  const [types, setTypes] = useState<MeetingType[]>([]);
  const [meetings, setMeetings] = useState<Meeting[]>([]);
  const [holidays, setHolidays] = useState<Holiday[]>([]);
  const [advisors, setAdvisors] = useState<Advisor[]>([]);
  const [year, setYear] = useState(new Date().getFullYear());

  const [leadId, setLeadId] = useState("");
  const [typeKey, setTypeKey] = useState("discovery");
  const [bookingUrl, setBookingUrl] = useState("");

  const [holidayDate, setHolidayDate] = useState("");
  const [holidayName, setHolidayName] = useState("");
  const [holidayBridge, setHolidayBridge] = useState(false);

  const [advisorName, setAdvisorName] = useState("");
  const [advisorEmail, setAdvisorEmail] = useState("");
  const [advisorCalendar, setAdvisorCalendar] = useState("");
  const [advisorUserEmail, setAdvisorUserEmail] = useState("");
  const [eligibility, setEligibility] = useState<Eligibility[]>([]);
  const [search, setSearch] = useState("");
  const [statusFilter, setStatusFilter] = useState("");
  const [page, setPage] = useState(0);

  async function loadMeetings() { setMeetings((await getJson<Meeting[]>("/api/meetings")) ?? []); }
  async function loadHolidays() { setHolidays((await getJson<Holiday[]>(`/api/meetings/holidays?year=${year}`)) ?? []); }
  async function loadAdvisors() { setAdvisors((await getJson<Advisor[]>("/api/meetings/advisors")) ?? []); }

  // Live updates: a client booking (or cancelling) refreshes the calendar without reloading.
  useEffect(() => onNotification((notification) => {
    if (notificationTopic(notification.type) !== "meetings") return;
    void getJson<Meeting[]>("/api/meetings").then((items) => setMeetings(items ?? []));
  }), []);

  useEffect(() => {
    let cancelled = false;
    (async () => {
      const [leadItems, typeItems, meetingItems, advisorItems] = await Promise.all([
        getJson<{ items: Lead[] }>("/api/leads?page=1&pageSize=100"),
        getJson<MeetingType[]>("/api/meetings/types"),
        getJson<Meeting[]>("/api/meetings"),
        getJson<Advisor[]>("/api/meetings/advisors"),
      ]);
      if (cancelled) return;
      if (leadItems) {
        setLeads(leadItems.items);
        if (leadItems.items[0]) setLeadId(leadItems.items[0].id);
      }
      setTypes(typeItems ?? []);
      setMeetings(meetingItems ?? []);
      setAdvisors(advisorItems ?? []);
    })();
    return () => { cancelled = true; };
  }, []);

  useEffect(() => {
    let cancelled = false;
    (async () => {
      const items = await getJson<Holiday[]>(`/api/meetings/holidays?year=${year}`);
      if (!cancelled) setHolidays(items ?? []);
    })();
    return () => { cancelled = true; };
  }, [year]);

  useEffect(() => {
    if (!leadId) return;
    let cancelled = false;
    (async () => {
      const res = await fetch(`/api/meetings/eligibility?leadId=${encodeURIComponent(leadId)}`);
      if (!res.ok || cancelled) return;
      const items = (await res.json()) as Eligibility[];
      if (!cancelled) setEligibility(items);
    })();
    return () => { cancelled = true; };
  }, [leadId]);

  async function createInvitation() {
    if (!leadId) return;
    const res = await fetch("/api/meetings/invitations", {
      method: "POST",
      headers: { "Content-Type": "application/json" },
      body: JSON.stringify({ leadId, meetingTypeKey: typeKey }),
    });
    if (!res.ok) { notify.error("No se pudo generar el enlace"); return; }
    const data = (await res.json()) as { bookingUrl: string };
    setBookingUrl(data.bookingUrl);
    notify.success("Enlace de agendamiento generado");
  }

  async function sendInvitation() {
    if (!leadId) return;
    const res = await fetch("/api/meetings/invitations/send", {
      method: "POST",
      headers: { "Content-Type": "application/json" },
      body: JSON.stringify({ leadId, meetingTypeKey: typeKey }),
    });
    if (!res.ok) { notify.error("No se pudo enviar (¿tipo no disponible para este lead?)"); return; }
    const data = (await res.json()) as { bookingUrl: string };
    setBookingUrl(data.bookingUrl);
    notify.success("Invitación enviada por correo al cliente");
  }

  const selectedEligibility = eligibility.find((e) => e.meetingTypeKey === typeKey);

  async function cancelMeeting(id: string) {
    if (!window.confirm("¿Cancelar esta reunión? Se notificará al cliente y se liberará el horario.")) return;
    const res = await fetch(`/api/meetings/${id}/cancel`, { method: "PUT" });
    if (res.ok) { notify.success("Reunión cancelada"); loadMeetings(); }
    else notify.error("No se pudo cancelar");
  }

  async function addHoliday() {
    if (!holidayDate || !holidayName.trim()) return;
    const res = await fetch("/api/meetings/holidays", {
      method: "POST",
      headers: { "Content-Type": "application/json" },
      body: JSON.stringify({ date: holidayDate, name: holidayName, isBridge: holidayBridge }),
    });
    if (res.ok) { notify.success("Festivo agregado"); setHolidayDate(""); setHolidayName(""); setHolidayBridge(false); loadHolidays(); }
    else notify.error("No se pudo agregar (¿fecha duplicada?)");
  }

  async function deleteHoliday(id: string) {
    const res = await fetch(`/api/meetings/holidays/${id}`, { method: "DELETE" });
    if (res.ok) { notify.success("Festivo eliminado"); loadHolidays(); }
    else notify.error("No se pudo eliminar");
  }

  async function addAdvisor() {
    if (!advisorName.trim() || !advisorEmail.trim()) return;
    const res = await fetch("/api/meetings/advisors", {
      method: "POST",
      headers: { "Content-Type": "application/json" },
      body: JSON.stringify({ name: advisorName, email: advisorEmail, calendarId: advisorCalendar || null, userEmail: advisorUserEmail || null }),
    });
    if (res.ok) { notify.success("Asesor agregado"); setAdvisorName(""); setAdvisorEmail(""); setAdvisorCalendar(""); setAdvisorUserEmail(""); loadAdvisors(); }
    else {
      const body = await res.json().catch(() => null) as { code?: string } | null;
      notify.error(body?.code ?? "No se pudo agregar el asesor");
    }
  }

  async function deleteAdvisor(id: string) {
    const res = await fetch(`/api/meetings/advisors/${id}`, { method: "DELETE" });
    if (res.ok) { notify.success("Asesor eliminado"); loadAdvisors(); }
    else notify.error("No se pudo eliminar");
  }

  const typeName = (key: string) => types.find((t) => t.key === key)?.name ?? key;

  const filteredMeetings = meetings.filter((m) => {
    if (statusFilter && m.status !== statusFilter) return false;
    const term = search.trim().toLowerCase();
    return !term || [m.attendeeName, m.attendeeEmail, typeName(m.meetingTypeKey)].some((value) => value.toLowerCase().includes(term));
  });
  const pageSize = 10;
  const pageCount = Math.max(1, Math.ceil(filteredMeetings.length / pageSize));
  const safePage = Math.min(page, pageCount - 1);
  const pagedMeetings = filteredMeetings.slice(safePage * pageSize, safePage * pageSize + pageSize);

  return (
    <div className="space-y-8">
      <div>
        <h1 className="font-heading text-2xl font-bold">Reuniones</h1>
        <p className="text-sm text-muted-foreground">Genera enlaces de agendamiento, revisa reuniones y administra festivos y asesores.</p>
      </div>

      <section className="space-y-3 rounded-2xl border border-border bg-card p-6">
        <h2 className="font-heading text-lg font-semibold">Generar enlace de agendamiento</h2>
        <div className="grid gap-3 md:grid-cols-3">
          <label className="text-sm">
            <span className="mb-1 block text-muted-foreground">Lead</span>
            <select className="w-full rounded-md border border-input bg-background px-3 py-2 text-sm" value={leadId} onChange={(e) => setLeadId(e.target.value)}>
              {leads.map((l) => <option key={l.id} value={l.id}>{l.name} · {l.email}</option>)}
              {leads.length === 0 && <option value="">Sin leads</option>}
            </select>
          </label>
          <label className="text-sm">
            <span className="mb-1 block text-muted-foreground">Tipo de reunión</span>
            <select className="w-full rounded-md border border-input bg-background px-3 py-2 text-sm" value={typeKey} onChange={(e) => setTypeKey(e.target.value)}>
              {types.map((t) => {
                const el = eligibility.find((e) => e.meetingTypeKey === t.key);
                return <option key={t.key} value={t.key} disabled={el ? !el.isEligible : false}>{t.name}{el && !el.isEligible ? " (no disponible)" : t.requiresSupportPlan ? " (plan Negocio/Premium)" : ""}</option>;
              })}
            </select>
          </label>
          <div className="flex items-end gap-2">
            <Button onClick={sendInvitation} disabled={!leadId || selectedEligibility?.isEligible === false}>Enviar por correo</Button>
            <Button variant="outline" onClick={createInvitation} disabled={!leadId || selectedEligibility?.isEligible === false}>Generar enlace</Button>
          </div>
        </div>
        {selectedEligibility && !selectedEligibility.isEligible && (
          <p className="rounded-lg bg-amber-50 p-3 text-sm text-amber-800">{selectedEligibility.reason}</p>
        )}
        {bookingUrl && (
          <div className="flex flex-wrap items-center gap-2 rounded-xl bg-muted/40 p-3 text-sm">
            <a href={bookingUrl} target="_blank" rel="noreferrer" className="break-all text-[var(--brand-cyan)] underline">{bookingUrl}</a>
            <Button size="sm" variant="outline" onClick={() => navigator.clipboard.writeText(bookingUrl).then(() => notify.success("Enlace copiado"))}>Copiar</Button>
          </div>
        )}
      </section>

      <MeetingsCalendar meetings={meetings} typeName={typeName} onCancel={cancelMeeting} onReload={loadMeetings} />

      <section className="space-y-3 rounded-2xl border border-border bg-card p-6">
        <h2 className="font-heading text-lg font-semibold">Reuniones agendadas</h2>
        <div className="flex flex-wrap items-center gap-3">
          <Input className="max-w-xs" placeholder="Buscar por cliente o tipo" value={search} onChange={(e) => { setSearch(e.target.value); setPage(0); }} />
          <select className="rounded-md border border-input bg-background px-3 py-2 text-sm" value={statusFilter} onChange={(e) => { setStatusFilter(e.target.value); setPage(0); }}>
            <option value="">Todas</option>
            <option value="confirmed">Confirmadas</option>
            <option value="cancelled">Canceladas</option>
            <option value="done">Realizadas</option>
          </select>
          <span className="text-sm text-muted-foreground">{filteredMeetings.length} resultado(s)</span>
          <Button size="sm" variant="outline" onClick={() => window.open("/api/meetings/export", "_blank")}>Exportar CSV</Button>
        </div>
        <div className="overflow-x-auto">
          <table className="w-full text-sm">
            <thead className="border-b border-border text-left text-muted-foreground">
              <tr><th className="py-2 pr-4">Fecha</th><th className="py-2 pr-4">Tipo</th><th className="py-2 pr-4">Cliente</th><th className="py-2 pr-4">Estado</th><th className="py-2">Acción</th></tr>
            </thead>
            <tbody>
              {pagedMeetings.map((m) => (
                <tr key={m.id} className="border-b border-border/60">
                  <td className="py-2 pr-4">{fmtDateTime(m.startsAt)}</td>
                  <td className="py-2 pr-4">{typeName(m.meetingTypeKey)}</td>
                  <td className="py-2 pr-4">{m.attendeeName}<div className="text-xs text-muted-foreground">{m.attendeeEmail}</div></td>
                  <td className="py-2 pr-4">{m.status === "confirmed" ? "Confirmada" : m.status === "done" ? "Realizada" : "Cancelada"}</td>
                  <td className="py-2">{m.status === "confirmed" && <Button size="sm" variant="outline" onClick={() => cancelMeeting(m.id)}>Cancelar</Button>}</td>
                </tr>
              ))}
              {pagedMeetings.length === 0 && <tr><td colSpan={5} className="py-6 text-center text-muted-foreground">{meetings.length === 0 ? "Aún no hay reuniones." : "Sin resultados con esos filtros."}</td></tr>}
            </tbody>
          </table>
        </div>
        {pageCount > 1 && (
          <div className="flex items-center justify-end gap-2 text-sm">
            <Button size="sm" variant="outline" disabled={safePage === 0} onClick={() => setPage(safePage - 1)}>Anterior</Button>
            <span className="text-muted-foreground">Página {safePage + 1} de {pageCount}</span>
            <Button size="sm" variant="outline" disabled={safePage >= pageCount - 1} onClick={() => setPage(safePage + 1)}>Siguiente</Button>
          </div>
        )}
      </section>

      <div className="grid gap-6 lg:grid-cols-2">
        <section className="space-y-3 rounded-2xl border border-border bg-card p-6">
          <div className="flex items-center justify-between">
            <h2 className="font-heading text-lg font-semibold">Festivos</h2>
            <select className="rounded-md border border-input bg-background px-2 py-1 text-sm" value={year} onChange={(e) => setYear(Number(e.target.value))}>
              {[year - 1, year, year + 1, year + 2].map((y) => <option key={y} value={y}>{y}</option>)}
            </select>
          </div>
          <div className="grid gap-2 sm:grid-cols-[1fr_1fr_auto_auto]">
            <Input type="date" value={holidayDate} onChange={(e) => setHolidayDate(e.target.value)} />
            <Input placeholder="Nombre" value={holidayName} onChange={(e) => setHolidayName(e.target.value)} />
            <label className="flex items-center gap-1 text-xs text-muted-foreground"><input type="checkbox" checked={holidayBridge} onChange={(e) => setHolidayBridge(e.target.checked)} />Puente</label>
            <Button size="sm" onClick={addHoliday}>Agregar</Button>
          </div>
          <ul className="max-h-64 space-y-1 overflow-auto text-sm">
            {holidays.map((h) => (
              <li key={h.id} className="flex items-center justify-between rounded-lg border border-border/60 px-3 py-1.5">
                <span>{h.date} · {h.name}{h.isBridge ? " (puente)" : ""}</span>
                <button type="button" onClick={() => deleteHoliday(h.id)} className="text-xs text-red-600 hover:underline">Eliminar</button>
              </li>
            ))}
          </ul>
        </section>

        <section className="space-y-3 rounded-2xl border border-border bg-card p-6">
          <h2 className="font-heading text-lg font-semibold">Asesores</h2>
          <div className="grid gap-2">
            <Input placeholder="Nombre" value={advisorName} onChange={(e) => setAdvisorName(e.target.value)} />
            <Input placeholder="Correo" value={advisorEmail} onChange={(e) => setAdvisorEmail(e.target.value)} />
            <Input placeholder="Google Calendar ID (opcional)" value={advisorCalendar} onChange={(e) => setAdvisorCalendar(e.target.value)} />
            <Input placeholder="Correo de usuario vinculado (opcional)" value={advisorUserEmail} onChange={(e) => setAdvisorUserEmail(e.target.value)} />
            <Button size="sm" onClick={addAdvisor}>Agregar asesor</Button>
          </div>
          <ul className="space-y-1 text-sm">
            {advisors.map((a) => (
              <li key={a.id} className="flex items-center justify-between rounded-lg border border-border/60 px-3 py-1.5">
                <span>{a.name} · {a.email} <span className="text-xs text-muted-foreground">{a.userEmail ? `· cuenta: ${a.userEmail}` : "· sin cuenta"}</span></span>
                <button type="button" onClick={() => deleteAdvisor(a.id)} className="text-xs text-red-600 hover:underline">Eliminar</button>
              </li>
            ))}
          </ul>
        </section>
      </div>
    </div>
  );
}
