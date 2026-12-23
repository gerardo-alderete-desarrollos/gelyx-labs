"use client";

import { useEffect, useState } from "react";
import { useTranslations } from "next-intl";
import { Button } from "@/components/ui/button";
import { Input } from "@/components/ui/input";
import { notify } from "@/lib/notify";

type Lead = {
  id: string;
  name: string;
  email: string;
  phone?: string | null;
  company?: string | null;
  service?: string | null;
  budget?: string | null;
  message: string;
  status: string;
  notes?: string | null;
  projectType?: string | null;
  timeline?: string | null;
  preferredContact?: string | null;
  meetingRequested?: boolean;
  meetingAt?: string | null;
  meetingStatus?: string | null;
  source?: string | null;
  respondedAt?: string | null;
  responseChannel?: string | null;
  responseSubject?: string | null;
  responseBody?: string | null;
  quoteJson?: string | null;
  quoteTotal?: number | null;
  createdAt: string;
};

type QuoteSummary = {
  packageName?: string; basePrice?: number;
  extras?: { label: string; price: number }[];
  supportPlanName?: string; annualSupport?: boolean; subtotal?: number;
};

type ResponseTemplate = { subject: string; bodyText: string; bookingUrl?: string | null };
type DeliveryResult = {
  whatsAppSentByApi?: boolean | null;
  whatsappFallbackUrl?: string | null;
};
type BookingLinkResult = {
  bookingUrl: string;
  subject: string;
  bodyText: string;
  emailSent: boolean;
  whatsAppSent: boolean;
  emailError?: string | null;
  whatsAppError?: string | null;
  whatsappFallbackUrl?: string | null;
};

const fmt = (n: number) => n.toLocaleString("es-MX");

function parseQuote(json?: string | null): QuoteSummary | null {
  if (!json) return null;
  try { return JSON.parse(json) as QuoteSummary; } catch { return null; }
}

const statusLabels: Record<string, string> = { new: "Nuevo", contacted: "Contactado", quoted: "Cotizado", responded: "Respondido", closed: "Cerrado" };
const meetingLabels: Record<string, string> = { requested: "Solicitada", scheduled: "Agendada", rescheduled: "Reprogramada", done: "Realizada", cancelled: "Cancelada" };
type LeadActivity = { id: string; type: string; description: string; createdAt: string };
const projectLabels: Record<string, string> = { landing: "Landing page", web: "Sitio web", ecommerce: "Tienda en línea", sistema: "Sistema a la medida", app: "App / producto", otro: "Otro" };

export function LeadsPage() {
  const t = useTranslations("leads");
  const errors = useTranslations("errors");
  const [items, setItems] = useState<Lead[]>([]);
  const [selected, setSelected] = useState<Lead | null>(null);
  const [notes, setNotes] = useState("");
  const [status, setStatus] = useState("new");
  const [meetingStatus, setMeetingStatus] = useState("");
  const [meetingAt, setMeetingAt] = useState("");
  const [subject, setSubject] = useState("");
  const [body, setBody] = useState("");
  const [activities, setActivities] = useState<LeadActivity[]>([]);
  const [search, setSearch] = useState("");
  const [statusFilter, setStatusFilter] = useState("");
  const [page, setPage] = useState(0);
  const [responding, setResponding] = useState(false);
  const [templateLoading, setTemplateLoading] = useState(false);
  const [sendingLink, setSendingLink] = useState(false);
  const [bookingResult, setBookingResult] = useState<BookingLinkResult | null>(null);

  const [total, setTotal] = useState(0);
  const pageSize = 10;

  async function load(searchTerm = search, statusValue = statusFilter, pageNumber = page) {
    const params = new URLSearchParams({ page: String(pageNumber + 1), pageSize: String(pageSize) });
    if (searchTerm.trim()) params.set("search", searchTerm.trim());
    if (statusValue) params.set("status", statusValue);
    const res = await fetch(`/api/leads?${params}`);
    if (!res.ok) return;
    const data = (await res.json()) as { items: Lead[]; total: number };
    setItems(data.items);
    setTotal(data.total);
  }

  useEffect(() => {
    let cancelled = false;
    const timer = setTimeout(async () => {
      const params = new URLSearchParams({ page: String(page + 1), pageSize: "10" });
      if (search.trim()) params.set("search", search.trim());
      if (statusFilter) params.set("status", statusFilter);
      const res = await fetch(`/api/leads?${params}`);
      if (cancelled || !res.ok) return;
      const data = (await res.json()) as { items: Lead[]; total: number };
      setItems(data.items);
      setTotal(data.total);
    }, 250);
    return () => { cancelled = true; clearTimeout(timer); };
  }, [page, statusFilter, search]);

  function open(lead: Lead) {
    setSelected(lead);
    setNotes(lead.notes ?? "");
    setStatus(lead.status);
    setMeetingStatus(lead.meetingStatus ?? (lead.meetingRequested ? "requested" : ""));
    setMeetingAt(lead.meetingAt ? lead.meetingAt.slice(0, 16) : "");
    setActivities([]);
    fetch(`/api/leads/${lead.id}/activities`)
      .then((r) => (r.ok ? r.json() : []))
      .then((items: LeadActivity[]) => setActivities(items))
      .catch(() => {});
    setBookingResult(null);
    setSubject("");
    setBody("");
    setTemplateLoading(true);
    fetch(`/api/leads/${lead.id}/response-template`)
      .then((r) => (r.ok ? (r.json() as Promise<ResponseTemplate>) : null))
      .then((template) => {
        if (!template) return;
        setSubject(template.subject);
        setBody(template.bodyText);
      })
      .catch(() => {})
      .finally(() => setTemplateLoading(false));
  }

  function errorMessage(code?: string): string {
    return code && errors.has(code) ? errors(code) : errors("generic");
  }

  function channelLabel(channel: string): string {
    return channel === "both" ? t("channelLabelBoth")
      : channel === "whatsapp" ? t("channelLabelWhatsApp")
        : t("channelLabelEmail");
  }

  function openFallbackWhatsApp(data: DeliveryResult | null) {
    if (data && !data.whatsAppSentByApi && data.whatsappFallbackUrl) {
      window.open(data.whatsappFallbackUrl, "_blank");
    }
  }

  async function sendBookingLink() {
    if (!selected || sendingLink) return;
    if (!window.confirm(t("sendBookingLinkConfirm"))) return;
    setSendingLink(true);
    try {
      const res = await fetch(`/api/leads/${selected.id}/booking-link`, { method: "POST" });
      const data = res.ok ? (await res.json()) as BookingLinkResult : null;
      if (res.ok && data) {
        setBookingResult(data);
        const channels = [
          data.emailSent ? t("channelEmail") : null,
          data.whatsAppSent ? t("channelWhatsApp") : null,
        ].filter(Boolean).join(" + ");
        notify.success(t("bookingLinkSent", { channels }));
        load();
      } else {
        const errorBody = (await res.json().catch(() => null)) as { code?: string } | null;
        const code = errorBody?.code;
        notify.error(code && errors.has(code) ? errors(code) : t("bookingLinkError"));
      }
    } finally {
      setSendingLink(false);
    }
  }

  async function save() {
    if (!selected) return;
    const res = await fetch(`/api/leads/${selected.id}`, {
      method: "PUT",
      headers: { "Content-Type": "application/json" },
      body: JSON.stringify({ status, notes, meetingStatus: meetingStatus || null, meetingAt: meetingAt ? new Date(meetingAt).toISOString() : null }),
    });
    if (res.ok) { notify.success("Lead actualizado"); load(); setSelected(null); }
    else notify.error("No se pudo actualizar");
  }

  async function resend(channel: "email" | "whatsapp" | "both") {
    if (!selected) return;
    if (!window.confirm(t("resendConfirm", { channel: channelLabel(channel) }))) return;
    const res = await fetch(`/api/leads/${selected.id}/resend`, {
      method: "POST",
      headers: { "Content-Type": "application/json" },
      body: JSON.stringify({ channel }),
    });
    const data = res.ok ? (await res.json()) as DeliveryResult : null;
    if (res.ok) {
      openFallbackWhatsApp(data);
      notify.success(channel === "both" ? t("resentBoth") : t("resentEmail"));
      load();
    } else {
      const errorBody = (await res.json().catch(() => null)) as { code?: string } | null;
      notify.error(errorMessage(errorBody?.code));
    }
  }

  async function respond(channel: "email" | "whatsapp" | "both") {
    if (!selected || responding) return;
    setResponding(true);
    try {
      const res = await fetch(`/api/leads/${selected.id}/respond`, { method: "POST", headers: { "Content-Type": "application/json" }, body: JSON.stringify({ channel, subject, body }) });
      const data = res.ok ? (await res.json()) as DeliveryResult : null;
      if (res.ok) {
        openFallbackWhatsApp(data);
        notify.success(channel === "both" ? t("sentBoth")
          : channel === "whatsapp" ? t("sentWhatsAppFallback")
            : t("sentEmail"));
        load();
        setSelected(null);
        return;
      }
      const errorBody = (await res.json().catch(() => null)) as { code?: string; title?: string; detail?: string } | null;
      const message = errorBody?.code === "lead_already_responded"
        ? "Esta cotización ya fue enviada. Usa \"Reenviar\" desde el detalle del lead."
        : errorMessage(errorBody?.code);
      notify.error(message);
    } finally {
      setResponding(false);
    }
  }

  const pageCount = Math.max(1, Math.ceil(total / pageSize));
  const safePage = Math.min(page, pageCount - 1);

  return (
    <div className="space-y-6">
      <div>
        <h1 className="font-heading text-2xl font-bold">Leads / Cotizaciones</h1>
        <p className="text-sm text-muted-foreground">Contactos recibidos desde la landing. Da seguimiento, agenda reunión y responde.</p>
      </div>
      <div className="flex flex-wrap items-center gap-3">
        <Input className="max-w-xs" placeholder="Buscar por nombre, correo, empresa o teléfono" value={search} onChange={(e) => { setSearch(e.target.value); setPage(0); }} />
        <select className="rounded-md border border-input bg-background px-3 py-2 text-sm" value={statusFilter} onChange={(e) => { setStatusFilter(e.target.value); setPage(0); }}>
          <option value="">Todos los estados</option>
          {Object.entries(statusLabels).map(([key, label]) => <option key={key} value={key}>{label}</option>)}
        </select>
        <span className="text-sm text-muted-foreground">{total} resultado(s)</span>
        <Button size="sm" variant="outline" onClick={() => window.open("/api/leads/export", "_blank")}>Exportar CSV</Button>
      </div>
      <div className="overflow-x-auto rounded-2xl border border-border bg-card">
        <table className="w-full text-sm">
          <thead className="border-b border-border bg-muted/40">
            <tr>
              <th className="px-4 py-3 text-left">Nombre</th>
              <th className="px-4 py-3 text-left">Contacto</th>
              <th className="px-4 py-3 text-left">Proyecto</th>
              <th className="px-4 py-3 text-left">Reunión</th>
              <th className="px-4 py-3 text-left">Estado</th>
              <th className="px-4 py-3 text-left">Acciones</th>
            </tr>
          </thead>
          <tbody>
            {items.map((l) => (
              <tr key={l.id} className="border-b border-border/60">
                <td className="px-4 py-3">
                  <div className="font-medium">{l.name}</div>
                  <div className="text-xs text-muted-foreground">{l.company || "-"}</div>
                  {l.source === "gelyx-ai" && <span className="mt-1 inline-block rounded-full bg-[var(--brand-cyan)]/15 px-2 py-0.5 text-[11px] font-medium text-[var(--brand-cyan)]">Gelyx AI</span>}
                </td>
                <td className="px-4 py-3">
                  <div>{l.email}</div>
                  <div className="text-xs text-muted-foreground">{l.phone || "-"}</div>
                </td>
                <td className="px-4 py-3">{projectLabels[l.projectType ?? ""] ?? l.service ?? "-"}</td>
                <td className="px-4 py-3">{l.meetingRequested ? <span className="rounded-full bg-amber-100 px-2 py-0.5 text-xs text-amber-800">{meetingLabels[l.meetingStatus ?? "requested"] ?? "Solicitada"}</span> : <span className="text-muted-foreground">-</span>}</td>
                <td className="px-4 py-3"><span className="rounded-full bg-muted px-2 py-0.5 text-xs">{statusLabels[l.status] ?? l.status}</span></td>
                <td className="px-4 py-3"><Button size="sm" variant="outline" onClick={() => open(l)}>Ver</Button></td>
              </tr>
            ))}
            {items.length === 0 && <tr><td className="px-4 py-8 text-center text-muted-foreground" colSpan={6}>{search || statusFilter ? "Sin resultados con esos filtros." : "Aún no hay leads."}</td></tr>}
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

      {selected && (
        <div className="rounded-2xl border border-border bg-card p-6 space-y-4">
          <div className="flex items-start justify-between gap-4">
            <div>
              <h2 className="font-heading text-lg font-semibold">{selected.name}</h2>
              <p className="text-sm text-muted-foreground">{selected.email} {selected.phone ? `· ${selected.phone}` : ""} {selected.company ? `· ${selected.company}` : ""}</p>
            </div>
            <Button variant="ghost" size="sm" onClick={() => setSelected(null)}>Cerrar</Button>
          </div>
          <div className="grid gap-3 text-sm md:grid-cols-2">
            <div><span className="text-muted-foreground">Proyecto:</span> {projectLabels[selected.projectType ?? ""] ?? "-"}</div>
            <div><span className="text-muted-foreground">Presupuesto:</span> {selected.budget ?? "-"}</div>
            <div><span className="text-muted-foreground">Timeline:</span> {selected.timeline ?? "-"}</div>
            <div><span className="text-muted-foreground">Contacto preferido:</span> {selected.preferredContact ?? "-"}</div>
            <div><span className="text-muted-foreground">Fuente:</span> {selected.source ?? "-"}</div>
            <div><span className="text-muted-foreground">Fecha:</span> {new Date(selected.createdAt).toLocaleString("es-MX")}</div>
          </div>
          {selected.source === "gelyx-ai" && (
            <div className="rounded-xl border border-[var(--brand-cyan)]/40 bg-[var(--brand-cyan)]/5 p-4 text-sm">
              <p className="font-medium">Prospecto captado por Gelyx AI (chat web)</p>
              <p className="mt-1 text-muted-foreground">
                El agente registró este lead desde la conversación. La selección de paquete, extras y presupuesto proviene del catálogo autorizado;
                revisa el detalle antes de cotizar.
              </p>
              {selected.quoteTotal != null && <p className="mt-2 font-medium">Estimado del chat: ${fmt(selected.quoteTotal)} MXN + IVA</p>}
            </div>
          )}
          <div className="rounded-xl bg-muted/40 p-4 text-sm whitespace-pre-wrap">{selected.message}</div>

          {(() => {
            const q = parseQuote(selected.quoteJson);
            if (!q) return null;
            return (
              <div className="rounded-xl border border-border p-4">
                <h3 className="font-heading text-sm font-semibold">{selected.source === "gelyx-ai" ? "Lo que pidió en el chat" : "Selección del cotizador"}</h3>
                <ul className="mt-2 space-y-1 text-sm text-muted-foreground">
                  {q.packageName && <li>• Paquete: {q.packageName} (${fmt(q.basePrice ?? 0)})</li>}
                  {(q.extras ?? []).map((e) => <li key={e.label}>• Extra: {e.label} (${fmt(e.price)})</li>)}
                  {q.supportPlanName && <li>• {q.annualSupport ? "Soporte anual" : "Soporte mensual"}: {q.supportPlanName}</li>}
                  {q.subtotal != null && <li className="font-medium text-foreground">• Total estimado: ${fmt(q.subtotal)} MXN + IVA</li>}
                </ul>
              </div>
            );
          })()}

          <div className="rounded-xl border border-[var(--brand-cyan)]/40 bg-[var(--brand-cyan)]/5 p-4 space-y-3">
            <div className="flex flex-wrap items-center justify-between gap-3">
              <div>
                <h3 className="font-heading text-sm font-semibold">{t("bookingLinkTitle")}</h3>
                <p className="text-xs text-muted-foreground">{t("bookingLinkDescription")}</p>
              </div>
              <Button size="sm" onClick={sendBookingLink} disabled={sendingLink}>
                {sendingLink ? t("sending") : t("sendBookingLink")}
              </Button>
            </div>
            {bookingResult && (
              <div className="space-y-2 rounded-lg bg-background/80 p-3 text-sm">
                <div className="flex flex-wrap items-center gap-2">
                  <span className="font-medium">{t("bookingLinkSent", { channels: [bookingResult.emailSent ? t("channelEmail") : null, bookingResult.whatsAppSent ? t("channelWhatsApp") : null].filter(Boolean).join(" + ") })}</span>
                  <Button size="sm" variant="outline" onClick={() => { navigator.clipboard.writeText(bookingResult.bookingUrl); notify.success(t("linkCopied")); }}>{t("copyLink")}</Button>
                  {bookingResult.whatsappFallbackUrl && <Button size="sm" variant="outline" onClick={() => window.open(bookingResult.whatsappFallbackUrl!, "_blank")}>{t("openWhatsApp")}</Button>}
                </div>
                <a className="break-all text-[var(--brand-cyan)] underline" href={bookingResult.bookingUrl} target="_blank" rel="noreferrer">{bookingResult.bookingUrl}</a>
                {(bookingResult.emailError || bookingResult.whatsAppError) && (
                  <p className="text-xs text-destructive">{[bookingResult.emailError, bookingResult.whatsAppError].filter(Boolean).join(" · ")}</p>
                )}
              </div>
            )}
          </div>

          <div className="grid gap-3 md:grid-cols-2">
            <label className="text-sm">
              <span className="mb-1 block text-muted-foreground">Estado del lead</span>
              <select className="w-full rounded-md border border-input bg-background px-3 py-2 text-sm" value={status} onChange={(e) => setStatus(e.target.value)}>
                <option value="new">Nuevo</option><option value="contacted">Contactado</option><option value="quoted">Cotizado</option><option value="responded">Respondido</option><option value="closed">Cerrado</option>
              </select>
            </label>
            <label className="text-sm">
              <span className="mb-1 block text-muted-foreground">Notas internas</span>
              <Input placeholder="Notas" value={notes} onChange={(e) => setNotes(e.target.value)} />
            </label>
          </div>

          <div className="rounded-xl border border-border p-4 space-y-3">
            <h3 className="font-heading text-sm font-semibold">Seguimiento de reunión</h3>
            <div className="grid gap-3 md:grid-cols-2">
              <label className="text-sm">
                <span className="mb-1 block text-muted-foreground">Estado de reunión</span>
                <select className="w-full rounded-md border border-input bg-background px-3 py-2 text-sm" value={meetingStatus} onChange={(e) => setMeetingStatus(e.target.value)}>
                  <option value="">Sin reunión</option><option value="requested">Solicitada</option><option value="scheduled">Agendada</option><option value="rescheduled">Reprogramada</option><option value="done">Realizada</option><option value="cancelled">Cancelada</option>
                </select>
              </label>
              <label className="text-sm">
                <span className="mb-1 block text-muted-foreground">Fecha/hora de reunión</span>
                <Input type="datetime-local" value={meetingAt} onChange={(e) => setMeetingAt(e.target.value)} />
              </label>
            </div>
            <p className="text-xs text-muted-foreground">Tip: agenda en Google Calendar y pega aquí la fecha para dar seguimiento.</p>
          </div>

          <Button onClick={save}>Guardar seguimiento</Button>

          <div className="rounded-xl border border-border p-4">
            <h3 className="font-heading text-sm font-semibold">Historial de seguimiento</h3>
            <ul className="mt-3 space-y-3 text-sm">
              {activities.map((a) => (
                <li key={a.id} className="flex gap-3">
                  <span className="mt-1.5 h-2 w-2 shrink-0 rounded-full bg-[var(--brand-cyan)]" />
                  <div>
                    <p>{a.description}</p>
                    <p className="text-xs text-muted-foreground">{new Date(a.createdAt).toLocaleString("es-MX")}</p>
                  </div>
                </li>
              ))}
              {activities.length === 0 && <li className="text-muted-foreground">Sin actividad registrada.</li>}
            </ul>
          </div>

          {selected.respondedAt ? (
            <div className="border-t border-border pt-4 space-y-2">
              <h3 className="font-heading text-sm font-semibold">Cotización enviada</h3>
              <p className="text-sm text-muted-foreground">
                {t("respondedVia", { date: new Date(selected.respondedAt).toLocaleString("es-MX"), channel: channelLabel(selected.responseChannel ?? "email") })}
              </p>
              {selected.responseSubject && <p className="text-sm font-medium">{selected.responseSubject}</p>}
              {selected.responseBody && <div className="max-h-60 overflow-auto rounded-xl bg-muted/40 p-4 text-sm whitespace-pre-wrap">{selected.responseBody}</div>}
              <div className="flex flex-wrap gap-3">
                <Button size="sm" onClick={() => resend("email")}>{t("resentEmail")}</Button>
                <Button size="sm" variant="outline" onClick={() => resend("whatsapp")}>{t("channelWhatsApp")}</Button>
                <Button size="sm" variant="outline" onClick={() => resend("both")}>{t("sendBoth")}</Button>
              </div>
            </div>
          ) : (
            <div className="border-t border-border pt-4 space-y-3">
              <h3 className="font-heading text-sm font-semibold">Responder cotización</h3>
              <p className="text-xs text-muted-foreground">La plantilla incluye el enlace para agendar reunión y se genera según la selección del cotizador; puedes ajustarla antes de enviar. Una vez enviada, ya no se puede volver a responder.</p>
              <Input placeholder="Asunto" value={subject} onChange={(e) => setSubject(e.target.value)} disabled={templateLoading} />
              <textarea className="flex w-full rounded-md border border-input bg-background px-3 py-2 text-sm shadow-xs" rows={10} value={body} onChange={(e) => setBody(e.target.value)} disabled={templateLoading} />
              <div className="flex flex-wrap gap-3">
                <Button onClick={() => respond("email")} disabled={responding || templateLoading}>{responding ? t("sending") : t("sentEmail")}</Button>
                <Button variant="outline" onClick={() => respond("whatsapp")} disabled={responding || templateLoading}>{t("channelWhatsApp")}</Button>
                <Button variant="outline" onClick={() => respond("both")} disabled={responding || templateLoading}>{t("sendBoth")}</Button>
              </div>
            </div>
          )}
        </div>
      )}
    </div>
  );
}
