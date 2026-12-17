"use client";

import { useEffect, useMemo, useState } from "react";
import { Button } from "@/components/ui/button";
import { Input } from "@/components/ui/input";
import { notify } from "@/lib/notify";
import { billingService } from "@/features/billing/services/billing.service";
import type { Invoice } from "@/features/billing/types/billing.types";

type Signature = { id: string; signerType: string; signerName: string; signerRfc: string | null; signedAt: string; documentHash: string };
type Milestone = { id: string; concept: string; percentage: number; amount: number; triggerType: string; triggerStatus: string | null; dueAt: string | null; status: string; paidAt: string | null; sortOrder: number };
type FinalQuote = { id: string; version: number; status: string; itemsJson: string; subtotal: number; tax: number; total: number; depositAmount: number; conditions: string | null; sentAt: string | null; createdAt: string; signatures: Signature[]; milestones?: Milestone[]; folio?: string | null; estimatedDeliveryAt?: string | null };
type Receipt = { id: string; amount: number; reference: string | null; link: string | null; status: string; receivedAt: string; verifiedAt: string | null; milestoneId?: string | null };
type QuoteItem = { concept: string; quantity: number; unitPrice: number };
type PlanItem = { concept: string; percentage: number; triggerType: string; triggerStatus: string | null; dueAt: string | null };
type BankSettings = { bankName: string; accountHolder: string; rfc: string; accountNumber: string; clabe: string; referencePrefix: string };

const quoteStatus: Record<string, string> = { draft: "Borrador", sent: "Enviada a firma", signed_by_client: "Firmada por cliente", signed_both: "Firmada por ambas partes", superseded: "Reemplazada" };
const receiptStatus: Record<string, string> = { pending: "Pendiente", verified: "Verificado", rejected: "Rechazado" };
const milestoneStatus: Record<string, string> = { pending: "Pendiente", due: "Por cobrar", submitted: "Comprobante enviado", paid: "Pagado", waived: "Condonado", overdue: "Vencido" };
const defaultPlan: PlanItem[] = [
  { concept: "Anticipo al iniciar", percentage: 50, triggerType: "status", triggerStatus: "intake", dueAt: null },
  { concept: "Avance en desarrollo", percentage: 30, triggerType: "status", triggerStatus: "in_development", dueAt: null },
  { concept: "Entrega final", percentage: 20, triggerType: "status", triggerStatus: "first_review", dueAt: null },
];

const bankKeys: (keyof BankSettings)[] = ["bankName", "accountHolder", "rfc", "accountNumber", "clabe", "referencePrefix"];
const bankLabels: Record<keyof BankSettings, string> = {
  bankName: "Banco", accountHolder: "Beneficiario", rfc: "RFC", accountNumber: "Cuenta", clabe: "CLABE", referencePrefix: "Prefijo de referencia",
};
const emptyBank: BankSettings = { bankName: "", accountHolder: "", rfc: "", accountNumber: "", clabe: "", referencePrefix: "" };

const money = (n: number) => n.toLocaleString("es-MX", { style: "currency", currency: "MXN" });

type LeadQuote = { packageName?: string | null; basePrice?: number; extras?: { label: string; price: number }[] | null };

/** Turns the pre-quote captured by the landing calculator into final quote line items. */
export function suggestedQuoteItems(quoteJson: string | null | undefined): QuoteItem[] {
  if (!quoteJson) return [];
  try {
    const quote = JSON.parse(quoteJson) as LeadQuote;
    const items: QuoteItem[] = [];
    if (quote.basePrice && quote.basePrice > 0) {
      items.push({ concept: quote.packageName ?? "Proyecto", quantity: 1, unitPrice: quote.basePrice });
    }
    for (const extra of quote.extras ?? []) {
      if (extra.label && extra.price > 0) items.push({ concept: extra.label, quantity: 1, unitPrice: extra.price });
    }
    return items;
  } catch {
    return [];
  }
}

export function FinalQuotePanel({ projectId }: { projectId: string }) {
  const [quotes, setQuotes] = useState<FinalQuote[]>([]);
  const [receipts, setReceipts] = useState<Receipt[]>([]);
  const [milestones, setMilestones] = useState<Milestone[]>([]);
  const [items, setItems] = useState<QuoteItem[]>([{ concept: "", quantity: 1, unitPrice: 0 }]);
  const [taxRate, setTaxRate] = useState("16");
  const [conditions, setConditions] = useState("");
  const [estimatedDelivery, setEstimatedDelivery] = useState("");
  const [invoices, setInvoices] = useState<Invoice[]>([]);
  const [invoiceReceipt, setInvoiceReceipt] = useState<Receipt | null>(null);
  const [leadId, setLeadId] = useState<string | null>(null);
  const [receiver, setReceiver] = useState({ rfc: "", legalName: "", taxRegime: "", postalCode: "", cfdiUse: "G03", email: "" });
  const [paymentForm, setPaymentForm] = useState("03");
  const [retentionIsr, setRetentionIsr] = useState("");
  const [retentionIva, setRetentionIva] = useState("");
  const [invoiceBusy, setInvoiceBusy] = useState(false);
  const [plan, setPlan] = useState<PlanItem[]>(defaultPlan);
  const [bank, setBank] = useState<BankSettings>(emptyBank);
  const [bankOpen, setBankOpen] = useState(false);
  const [busy, setBusy] = useState(false);

  async function load() {
    const [quotesRes, receiptsRes, milestonesRes, invoicesRes, projectRes] = await Promise.all([
      fetch(`/api/client-projects/${projectId}/final-quotes`),
      fetch(`/api/client-projects/${projectId}/receipts`),
      fetch(`/api/client-projects/${projectId}/milestones`),
      fetch(`/api/billing/invoices?projectId=${projectId}`),
      fetch(`/api/client-projects/${projectId}`),
    ]);
    const projectLeadId = projectRes.ok ? ((await projectRes.json()) as { leadId: string | null }).leadId : null;
    setLeadId(projectLeadId);
    if (quotesRes.ok) {
      const list = (await quotesRes.json()) as FinalQuote[];
      setQuotes(list);
      const current = list.find((q) => q.status !== "superseded") ?? list[0];
      if (current) {
        try {
          const parsed = JSON.parse(current.itemsJson) as QuoteItem[];
          if (parsed.length > 0) setItems(parsed);
        } catch { /* keep current items */ }
        setConditions(current.conditions ?? "");
        setEstimatedDelivery(current.estimatedDeliveryAt ? current.estimatedDeliveryAt.slice(0, 10) : "");
        if (current.milestones && current.milestones.length > 0) {
          setPlan(current.milestones.map((m) => ({ concept: m.concept, percentage: m.percentage, triggerType: m.triggerType, triggerStatus: m.triggerStatus, dueAt: m.dueAt })));
        }
      } else if (projectLeadId) {
        // No final quote yet: preload what the client requested (package + extras, with their prices).
        const leadRes = await fetch(`/api/leads/${projectLeadId}`);
        const suggestion = leadRes.ok ? suggestedQuoteItems(((await leadRes.json()) as { quoteJson: string | null }).quoteJson) : [];
        if (suggestion.length > 0) setItems(suggestion);
      }
    }
    if (receiptsRes.ok) setReceipts((await receiptsRes.json()) as Receipt[]);
    if (milestonesRes.ok) setMilestones((await milestonesRes.json()) as Milestone[]);
    if (invoicesRes.ok) setInvoices((await invoicesRes.json()) as Invoice[]);
  }

  async function loadBank() {
    const res = await fetch("/api/settings");
    if (!res.ok) return;
    const settings = (await res.json()) as { key: string; value: string }[];
    const next = { ...emptyBank };
    for (const key of bankKeys) {
      const raw = settings.find((s) => s.key === `payments.${key}`)?.value ?? "";
      next[key] = raw.startsWith('"') && raw.endsWith('"') ? raw.slice(1, -1) : raw;
    }
    setBank(next);
  }

  useEffect(() => {
    let cancelled = false;
    (async () => {
      if (cancelled) return;
      await load();
    })();
    return () => { cancelled = true; };
    // eslint-disable-next-line react-hooks/exhaustive-deps
  }, [projectId]);

  const timeline = useMemo(() => {
    const entries: { at: string; text: string }[] = [];
    for (const quote of quotes) {
      const label = quote.folio ?? `v${quote.version}`;
      entries.push({ at: quote.createdAt, text: `Cotización ${label} creada` });
      if (quote.sentAt) entries.push({ at: quote.sentAt, text: `Cotización ${label} enviada a firma` });
      for (const sig of quote.signatures) {
        entries.push({ at: sig.signedAt, text: `${sig.signerType === "client" ? "Cliente" : "GELYX"} firmó ${label}` });
      }
    }
    for (const receipt of receipts) {
      entries.push({ at: receipt.receivedAt, text: `Comprobante recibido (${money(receipt.amount)}) · ${receiptStatus[receipt.status] ?? receipt.status}` });
    }
    return entries.sort((a, b) => b.at.localeCompare(a.at));
  }, [quotes, receipts]);

  const subtotal = items.reduce((sum, item) => sum + item.quantity * item.unitPrice, 0);
  const tax = Math.round(subtotal * (Number(taxRate) || 0)) / 100;
  const total = subtotal + tax;
  const currentQuote = quotes.find((q) => q.status !== "superseded") ?? quotes[0];
  const quotedTotal = currentQuote?.total ?? total;
  const paidTotal = receipts.filter((r) => r.status === "verified").reduce((sum, r) => sum + r.amount, 0);

  function updateItem(index: number, patch: Partial<QuoteItem>) {
    setItems((prev) => prev.map((item, i) => (i === index ? { ...item, ...patch } : item)));
  }

  function updatePlan(index: number, patch: Partial<PlanItem>) {
    setPlan((prev) => prev.map((item, i) => (i === index ? { ...item, ...patch } : item)));
  }

  async function payMilestone(id: string) {
    const res = await fetch(`/api/client-projects/milestones/${id}/payment`, { method: "POST" });
    if (!res.ok) { notify.error("No se pudo generar el link de pago"); return; }
    const body = (await res.json()) as { initPoint?: string };
    if (!body.initPoint) { notify.error("No se pudo generar el link de pago"); return; }
    window.open(body.initPoint, "_blank", "noopener,noreferrer");
  }

  async function saveQuote() {
    const clean = items.filter((i) => i.concept.trim() && i.quantity > 0);
    if (clean.length === 0) { notify.error("Agrega al menos una partida"); return; }
    const cleanPlan = plan.filter((p) => p.concept.trim() && p.percentage > 0);
    if (cleanPlan.length === 0) { notify.error("Agrega al menos un hito de pago"); return; }
    const sum = cleanPlan.reduce((acc, p) => acc + p.percentage, 0);
    if (Math.abs(sum - 100) > 0.5) { notify.error(`Los porcentajes deben sumar 100% (actual: ${sum.toFixed(2)}%)`); return; }
    // The deposit is the first milestone of the payment plan, not a separate input.
    const depositAmount = Math.round(total * (Number(cleanPlan[0]?.percentage) || 0)) / 100;
    setBusy(true);
    const res = await fetch(`/api/client-projects/${projectId}/final-quotes`, {
      method: "POST",
      headers: { "Content-Type": "application/json" },
      body: JSON.stringify({ items: clean, taxRate: Number(taxRate) || 0, depositAmount, conditions: conditions || null, plan: cleanPlan, estimatedDeliveryAt: estimatedDelivery || null }),
    });
    setBusy(false);
    if (res.ok) {
      notify.success("Cotización final guardada");
      load();
      return;
    }
    const body = (await res.json().catch(() => null)) as { code?: string } | null;
    const messages: Record<string, string> = {
      payment_plan_locked: "El plan de pagos ya tiene comprobantes registrados y no se puede regenerar.",
      payment_plan_invalid: "El plan de pagos no es válido. Revisa los porcentajes.",
    };
    notify.error(messages[body?.code ?? ""] ?? "No se pudo guardar");
  }

  async function quoteAction(quoteId: string, action: "send" | "sign") {
    setBusy(true);
    const res = await fetch(`/api/client-projects/final-quotes/${quoteId}/${action}`, { method: "POST" });
    setBusy(false);
    if (res.ok) { notify.success(action === "send" ? "Enviada al cliente por correo" : "Firmada por GELYX Labs"); load(); }
    else notify.error(action === "sign" ? "No se pudo firmar (¿falta la firma del cliente?)" : "No se pudo enviar");
  }

  async function verifyReceipt(id: string, status: "verified" | "rejected") {
    const res = await fetch(`/api/client-projects/payment-receipts/${id}/status`, {
      method: "PUT",
      headers: { "Content-Type": "application/json" },
      body: JSON.stringify({ status }),
    });
    if (res.ok) { notify.success(status === "verified" ? "Comprobante verificado" : "Comprobante rechazado"); load(); }
    else notify.error("No se pudo actualizar");
  }

  async function openInvoiceForm(receipt: Receipt) {
    setInvoiceReceipt(receipt);
    setPaymentForm("03");
    setRetentionIsr("");
    setRetentionIva("");
    if (!leadId) return;
    const res = await fetch(`/api/billing/profiles/${leadId}`);
    if (!res.ok) return;
    const profile = (await res.json()) as { rfc: string; legalName: string; taxRegime: string; postalCode: string; cfdiUse: string; email: string } | null;
    if (profile) setReceiver(profile);
  }

  async function createInvoice() {
    if (!invoiceReceipt) return;
    setInvoiceBusy(true);
    try {
      await billingService.createInvoice({
        receiptId: invoiceReceipt.id,
        receiver,
        paymentForm,
        retentionIsr: retentionIsr.trim() === "" ? null : Number(retentionIsr),
        retentionIva: retentionIva.trim() === "" ? null : Number(retentionIva),
      });
      notify.success("Factura timbrada");
      setInvoiceReceipt(null);
      await load();
    } catch (error) {
      notify.error(error instanceof Error && error.message === "billing_issuer_not_configured"
        ? "Faltan los datos fiscales del emisor (Configuración → Facturación)"
        : "No se pudo facturar");
    } finally {
      setInvoiceBusy(false);
    }
  }

  async function cancelInvoice(invoice: Invoice) {
    const reason = window.prompt("Motivo de cancelación SAT (01, 02, 03 o 04):", "02");
    if (!reason) return;
    try {
      await billingService.cancelInvoice(invoice.id, reason);
      notify.success("Factura cancelada");
      await load();
    } catch {
      notify.error("No se pudo cancelar la factura");
    }
  }

  async function saveBank() {
    setBusy(true);
    const results = await Promise.all(bankKeys.map((key) =>
      fetch(`/api/settings/payments.${key}`, {
        method: "PUT",
        headers: { "Content-Type": "application/json" },
        body: JSON.stringify({ value: bank[key] }),
      })));
    setBusy(false);
    if (results.every((r) => r.ok)) { notify.success("Datos bancarios guardados"); setBankOpen(false); }
    else notify.error("No se pudieron guardar todos los datos");
  }

  return (
    <div className="space-y-4 rounded-xl border border-border p-4">
      <h3 className="font-heading text-sm font-semibold">Cotización final y firma</h3>

      <div className="space-y-2">
        {items.map((item, index) => (
          <div key={index} className="grid gap-2 sm:grid-cols-[1fr_80px_120px_auto]">
            <Input placeholder="Concepto" value={item.concept} onChange={(e) => updateItem(index, { concept: e.target.value })} />
            <Input type="number" min={1} placeholder="Cant." value={item.quantity} onChange={(e) => updateItem(index, { quantity: Number(e.target.value) || 0 })} />
            <Input type="number" min={0} placeholder="P. unitario" value={item.unitPrice} onChange={(e) => updateItem(index, { unitPrice: Number(e.target.value) || 0 })} />
            <Button size="sm" variant="ghost" onClick={() => setItems((prev) => prev.filter((_, i) => i !== index))} disabled={items.length === 1}>Quitar</Button>
          </div>
        ))}
        <Button size="sm" variant="outline" onClick={() => setItems((prev) => [...prev, { concept: "", quantity: 1, unitPrice: 0 }])}>+ Partida</Button>
      </div>

      <div className="grid gap-3 md:grid-cols-3">
        <label className="text-sm"><span className="mb-1 block text-muted-foreground">IVA (%)</span><Input type="number" value={taxRate} onChange={(e) => setTaxRate(e.target.value)} /></label>
        <div className="text-sm"><span className="mb-1 block text-muted-foreground">Totales</span><p>Subtotal {money(subtotal)} · IVA {money(tax)} · <strong>Total {money(total)}</strong></p></div>
      </div>
      <textarea aria-label="Condiciones" className="flex w-full rounded-md border border-input bg-background px-3 py-2 text-sm" rows={3} placeholder="Condiciones (opcional)" value={conditions} onChange={(e) => setConditions(e.target.value)} />

      <label className="text-sm">
        <span className="mb-1 block text-muted-foreground">Fecha estimada de entrega (opcional)</span>
        <Input type="date" value={estimatedDelivery} onChange={(e) => setEstimatedDelivery(e.target.value)} />
      </label>

      <div className="space-y-2 rounded-xl border border-border/60 p-3">
        <div className="flex items-center justify-between gap-2">
          <div>
            <h4 className="text-sm font-semibold">Plan de pagos</h4>
            <p className="text-xs text-muted-foreground">Define hitos por porcentaje. El último se ajusta para cerrar el total.</p>
          </div>
          <Button size="sm" variant="outline" onClick={() => setPlan((prev) => [...prev, { concept: "", percentage: 0, triggerType: "manual", triggerStatus: null, dueAt: null }])}>+ Hito</Button>
        </div>
        {plan.map((item, index) => (
          <div key={index} className="grid gap-2 sm:grid-cols-[1fr_90px_150px_150px_auto]">
            <Input placeholder="Concepto" value={item.concept} onChange={(e) => updatePlan(index, { concept: e.target.value })} />
            <Input type="number" min={0} max={100} placeholder="%" value={item.percentage} onChange={(e) => updatePlan(index, { percentage: Number(e.target.value) || 0 })} />
            <select className="rounded-md border border-input bg-background px-3 py-2 text-sm" value={item.triggerType} onChange={(e) => updatePlan(index, { triggerType: e.target.value })}>
              <option value="status">Por estado</option>
              <option value="date">Por fecha</option>
              <option value="manual">Manual</option>
            </select>
            {item.triggerType === "status" ? (
              <select className="rounded-md border border-input bg-background px-3 py-2 text-sm" value={item.triggerStatus ?? ""} onChange={(e) => updatePlan(index, { triggerStatus: e.target.value || null })}>
                <option value="">Estado...</option>
                <option value="quoted">Cotizado</option>
                <option value="accepted">Aceptado</option>
                <option value="intake">Insumos</option>
                <option value="in_development">En desarrollo</option>
                <option value="first_review">Primera revisión</option>
                <option value="delivery">Entrega</option>
                <option value="done">Terminado</option>
              </select>
            ) : item.triggerType === "date" ? (
              <Input type="date" value={item.dueAt ? item.dueAt.slice(0,10) : ""} onChange={(e) => updatePlan(index, { dueAt: e.target.value ? new Date(e.target.value + "T12:00:00Z").toISOString() : null })} />
            ) : <div className="text-xs text-muted-foreground self-center">El admin lo activa</div>}
            <Button size="sm" variant="ghost" onClick={() => setPlan((prev) => prev.filter((_, i) => i !== index))} disabled={plan.length === 1}>Quitar</Button>
          </div>
        ))}
        <p className="text-xs text-muted-foreground">Suma: {plan.reduce((a, p) => a + (Number(p.percentage) || 0), 0).toFixed(2)}% · Total cotización {money(total)}</p>
      </div>
      <div className="flex flex-wrap gap-2">
        <Button size="sm" onClick={saveQuote} disabled={busy}>Guardar cotización</Button>
        <Button size="sm" variant="outline" onClick={() => { setBankOpen((v) => !v); if (!bankOpen) loadBank(); }}>{bankOpen ? "Ocultar datos bancarios" : "Datos bancarios"}</Button>
      </div>

      {bankOpen && (
        <div className="space-y-2 rounded-xl border border-border/60 p-3">
          <p className="text-xs text-muted-foreground">Se envían al cliente cuando ambas partes firman.</p>
          <div className="grid gap-2 md:grid-cols-2">
            {bankKeys.map((key) => (
              <label key={key} className="text-sm"><span className="mb-1 block text-muted-foreground">{bankLabels[key]}</span><Input value={bank[key]} onChange={(e) => setBank((prev) => ({ ...prev, [key]: e.target.value }))} /></label>
            ))}
          </div>
          <Button size="sm" variant="outline" onClick={saveBank} disabled={busy}>Guardar datos bancarios</Button>
        </div>
      )}

      <div className="space-y-2">
        {quotes.map((quote) => (
          <div key={quote.id} className="flex flex-wrap items-center justify-between gap-2 rounded-lg border border-border/60 px-3 py-2 text-sm">
            <span>
              {quote.folio ? `${quote.folio} · ` : ""}v{quote.version} · {quoteStatus[quote.status] ?? quote.status} · {money(quote.total)}{quote.estimatedDeliveryAt ? ` · entrega est. ${new Date(quote.estimatedDeliveryAt).toLocaleDateString("es-MX")}` : ""}
              {quote.signatures.length > 0 && (
                <span className="block text-xs text-muted-foreground">
                  {quote.signatures.map((s) => `${s.signerType === "client" ? "Cliente" : "GELYX"}: ${s.signerName}`).join(" · ")}
                  {" · "}
                  {quote.signatures.map((s) => (
                    <a key={s.id} className="underline hover:text-foreground" href={`/api/client-projects/quote-signatures/${s.id}/document`} target="_blank" rel="noreferrer">ver documento firmado ({s.signerType === "client" ? "cliente" : "GELYX"})</a>
                  ))}
                </span>
              )}
            </span>
            <span className="flex gap-2">
              {(quote.status === "draft" || quote.status === "sent") && <Button size="sm" variant="outline" onClick={() => quoteAction(quote.id, "send")} disabled={busy}>Enviar a firma</Button>}
              {quote.status === "signed_by_client" && <Button size="sm" onClick={() => quoteAction(quote.id, "sign")} disabled={busy}>Firmar GELYX</Button>}
            </span>
          </div>
        ))}
        {quotes.length === 0 && <p className="text-sm text-muted-foreground">Sin cotización final todavía.</p>}
      </div>

      <div>
        <h4 className="text-sm font-semibold">Historial del proyecto</h4>
        <ul className="mt-2 space-y-2 text-sm">
          {timeline.map((entry, index) => (
            <li key={index} className="flex gap-3">
              <span className="mt-1.5 h-2 w-2 shrink-0 rounded-full bg-[var(--brand-cyan)]" />
              <div>
                <p>{entry.text}</p>
                <p className="text-xs text-muted-foreground">{new Date(entry.at).toLocaleString("es-MX")}</p>
              </div>
            </li>
          ))}
          {timeline.length === 0 && <li className="text-muted-foreground">Sin eventos todavía.</li>}
        </ul>
      </div>

      <div className="space-y-2">
        <div className="flex flex-wrap items-center justify-between gap-2">
          <h4 className="text-sm font-semibold">Hitos de pago</h4>
          <p className="text-xs text-muted-foreground">Cobrado {money(paidTotal)} / {money(quotedTotal)} · Pendiente {money(Math.max(quotedTotal - paidTotal, 0))}</p>
        </div>
        <div className="h-2 overflow-hidden rounded-full bg-muted" role="progressbar" aria-valuemin={0} aria-valuemax={100} aria-valuenow={quotedTotal > 0 ? Math.round((paidTotal / quotedTotal) * 100) : 0}>
          <div className="h-full rounded-full bg-emerald-500 transition-all" style={{ width: `${quotedTotal > 0 ? Math.min((paidTotal / quotedTotal) * 100, 100) : 0}%` }} />
        </div>
        <ul className="space-y-1 text-sm">
          {milestones.map((m) => (
            <li key={m.id} className="flex flex-wrap items-center justify-between gap-2 rounded-lg border border-border/60 px-3 py-1.5">
              <span>{m.concept} · {m.percentage}% · {money(m.amount)} · <span className="text-muted-foreground">{milestoneStatus[m.status] ?? m.status}</span>{m.dueAt ? ` · vence ${new Date(m.dueAt).toLocaleDateString("es-MX")}` : ""}</span>
              <span className="flex gap-2">
                {m.status !== "paid" && m.status !== "waived" && <button type="button" className="min-h-6 py-1 text-xs text-sky-700 hover:underline" onClick={() => payMilestone(m.id)}>Link de pago</button>}
                {m.status !== "paid" && <button type="button" className="min-h-6 py-1 text-xs text-emerald-700 hover:underline" onClick={() => fetch(`/api/client-projects/milestones/${m.id}/status`, {method:"PUT",headers:{"Content-Type":"application/json"},body:JSON.stringify({status:"paid"})}).then(r=>{ if(r.ok){notify.success("Hito marcado como pagado"); load();} else notify.error("No se pudo actualizar"); })}>Marcar pagado</button>}
                {m.status !== "waived" && m.status !== "paid" && <button type="button" className="min-h-6 py-1 text-xs text-muted-foreground hover:underline" onClick={() => { const reason = window.prompt("Motivo de condonación (opcional):") ?? undefined; fetch(`/api/client-projects/milestones/${m.id}/status`, {method:"PUT",headers:{"Content-Type":"application/json"},body:JSON.stringify({status:"waived", reason})}).then(r=>{ if(r.ok){notify.success("Hito condonado"); load();} else notify.error("No se pudo actualizar"); }); }}>Condonar</button>}
              </span>
            </li>
          ))}
          {milestones.length === 0 && <li className="text-muted-foreground">Sin hitos (guarda la cotización para generarlos).</li>}
        </ul>
      </div>

      <div>
        <h4 className="text-sm font-semibold">Comprobantes de pago</h4>
        <ul className="mt-2 space-y-1 text-sm">
          {receipts.map((receipt) => (
            <li key={receipt.id} className="flex flex-wrap items-center justify-between gap-2 rounded-lg border border-border/60 px-3 py-1.5">
              <span>
                {money(receipt.amount)} · {receipt.reference ?? "sin referencia"} · {receiptStatus[receipt.status] ?? receipt.status}
                {receipt.link && <a className="ml-2 underline" href={receipt.link} target="_blank" rel="noreferrer">ver comprobante</a>}
              </span>
              {receipt.status === "pending" && (
                <span className="flex gap-2">
                  <button type="button" className="text-xs text-emerald-700 hover:underline" onClick={() => verifyReceipt(receipt.id, "verified")}>Verificar</button>
                  <button type="button" className="text-xs text-red-600 hover:underline" onClick={() => verifyReceipt(receipt.id, "rejected")}>Rechazar</button>
                </span>
              )}
              {receipt.status === "verified" && !invoices.some((invoice) => invoice.paymentReceiptId === receipt.id) && (
                <button type="button" className="text-xs text-sky-700 hover:underline" onClick={() => openInvoiceForm(receipt)}>Facturar</button>
              )}
            </li>
          ))}
          {receipts.length === 0 && <li className="text-muted-foreground">Sin comprobantes.</li>}
        </ul>

        {invoiceReceipt && (
          <div className="mt-3 space-y-2 rounded-xl border border-border/60 p-3">
            <div className="flex items-center justify-between gap-2">
              <h5 className="text-sm font-semibold">Facturar {money(invoiceReceipt.amount)}</h5>
              <button type="button" className="text-xs text-muted-foreground hover:underline" onClick={() => setInvoiceReceipt(null)}>Cerrar</button>
            </div>
            <div className="grid gap-2 sm:grid-cols-2">
              {([
                ["rfc", "RFC"],
                ["legalName", "Razón social"],
                ["taxRegime", "Régimen fiscal (601, 612, 616…)"],
                ["postalCode", "Código postal fiscal"],
                ["cfdiUse", "Uso de CFDI (G03, S01…)"],
                ["email", "Correo para la factura"],
              ] as const).map(([key, label]) => (
                <label key={key} className="text-sm">
                  <span className="mb-1 block text-muted-foreground">{label}</span>
                  <Input value={receiver[key]} onChange={(event) => setReceiver((prev) => ({ ...prev, [key]: event.target.value }))} />
                </label>
              ))}
            </div>
            <div className="grid gap-2 sm:grid-cols-3">
              <label className="text-sm">
                <span className="mb-1 block text-muted-foreground">Forma de pago</span>
                <select className="w-full rounded-md border border-input bg-background px-3 py-2 text-sm" value={paymentForm} onChange={(event) => setPaymentForm(event.target.value)}>
                  <option value="03">03 · Transferencia</option>
                  <option value="04">04 · Tarjeta de crédito</option>
                  <option value="28">28 · Tarjeta de débito</option>
                  <option value="99">99 · Por definir</option>
                </select>
              </label>
              <label className="text-sm">
                <span className="mb-1 block text-muted-foreground">Retención ISR (auto si vacío)</span>
                <Input type="number" value={retentionIsr} onChange={(event) => setRetentionIsr(event.target.value)} />
              </label>
              <label className="text-sm">
                <span className="mb-1 block text-muted-foreground">Retención IVA (auto si vacío)</span>
                <Input type="number" value={retentionIva} onChange={(event) => setRetentionIva(event.target.value)} />
              </label>
            </div>
            <p className="text-xs text-muted-foreground">A las personas morales se les aplican retenciones de ISR e IVA por defecto; puedes ajustarlas.</p>
            <div className="flex justify-end">
              <Button size="sm" onClick={createInvoice} disabled={invoiceBusy || !receiver.rfc.trim() || !receiver.legalName.trim()}>
                {invoiceBusy ? "Timbrando…" : "Timbrar factura"}
              </Button>
            </div>
          </div>
        )}

        {invoices.length > 0 && (
          <div className="mt-4">
            <h5 className="text-sm font-semibold">Facturas del proyecto</h5>
            <ul className="mt-2 space-y-1 text-sm">
              {invoices.map((invoice) => (
                <li key={invoice.id} className="flex flex-wrap items-center justify-between gap-2 rounded-lg border border-border/60 px-3 py-1.5">
                  <span>
                    {invoice.series}-{invoice.folio} · {invoice.receiverName} ({invoice.receiverRfc}) · {money(invoice.total)} ·{" "}
                    <span className={invoice.status === "stamped" ? "text-emerald-700" : invoice.status === "cancelled" ? "text-red-600" : "text-amber-700"}>{invoice.status}</span>
                    {invoice.uuid && <span className="block break-all text-xs text-muted-foreground">UUID: {invoice.uuid}</span>}
                  </span>
                  <span className="flex gap-2">
                    {invoice.status === "stamped" && (
                      <a className="text-xs text-sky-700 hover:underline" href={`/api/billing/invoices/${invoice.id}/xml`} target="_blank" rel="noreferrer">XML</a>
                    )}
                    {invoice.status === "stamped" && (
                      <button type="button" className="text-xs text-red-600 hover:underline" onClick={() => cancelInvoice(invoice)}>Cancelar</button>
                    )}
                  </span>
                </li>
              ))}
            </ul>
          </div>
        )}
      </div>
    </div>
  );
}
