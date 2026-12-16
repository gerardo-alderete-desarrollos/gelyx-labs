"use client";

import { useEffect, useMemo, useRef, useState } from "react";
import { useTranslations } from "next-intl";
import { useParams } from "next/navigation";
import { Button } from "@/components/ui/button";
import { Input } from "@/components/ui/input";

type Signature = { signerType: string; signerName: string; signerRfc: string | null; signedAt: string };
type QuoteItem = { concept: string; quantity: number; unitPrice: number };
type Milestone = { id: string; concept: string; percentage: number; amount: number; triggerType: string; triggerStatus: string | null; dueAt: string | null; status: string; paidAt: string | null; sortOrder: number };
type PublicQuote = {
  projectName: string;
  status: string;
  itemsJson: string;
  subtotal: number;
  tax: number;
  total: number;
  depositAmount: number;
  conditions: string | null;
  documentHash: string | null;
  signatures: Signature[];
  canClientSign: boolean;
  canRegisterReceipt: boolean;
  bankLines: string[];
  milestones: Milestone[];
  canClientReject: boolean;
  rejectionReason: string | null;
};

const milestoneStatus: Record<string, string> = { pending: "Pendiente", due: "Por pagar", submitted: "Comprobante enviado", paid: "Pagado", waived: "Condonado", overdue: "Vencido" };

const money = (n: number) => n.toLocaleString("es-MX", { style: "currency", currency: "MXN" });

const statusText: Record<string, string> = {
  draft: "En preparación",
  sent: "Pendiente de tu firma",
  signed_by_client: "Firmada por el cliente · falta GELYX Labs",
  signed_both: "Firmada por ambas partes",
  superseded: "Reemplazada por una versión nueva",
};

export default function FirmaPage() {
  const t = useTranslations("contract");
  const params = useParams<{ token: string }>();
  const token = params.token;
  const [quote, setQuote] = useState<PublicQuote | null>(null);
  const contractFrameRef = useRef<HTMLIFrameElement | null>(null);
  const [error, setError] = useState<string | null>(null);
  const [name, setName] = useState("");
  const [rfc, setRfc] = useState("");
  const [email, setEmail] = useState("");
  const [position, setPosition] = useState("");
  const [accepted, setAccepted] = useState(false);
  const [sending, setSending] = useState(false);
  const [receiptAmount, setReceiptAmount] = useState("");
  const [receiptReference, setReceiptReference] = useState("");
  const [receiptLink, setReceiptLink] = useState("");
  const [receiptMilestoneId, setReceiptMilestoneId] = useState("");
  const [payingMilestoneId, setPayingMilestoneId] = useState<string | null>(null);
  const [receiptSent, setReceiptSent] = useState(false);
  const [receiptFile, setReceiptFile] = useState<File | null>(null);
  const [rejectReason, setRejectReason] = useState("");
  const [rejecting, setRejecting] = useState(false);
  const [otpSent, setOtpSent] = useState(false);
  const [code, setCode] = useState("");

  const items = useMemo<QuoteItem[]>(() => {
    try { return JSON.parse(quote?.itemsJson ?? "[]") as QuoteItem[]; } catch { return []; }
  }, [quote]);

  useEffect(() => {
    let cancelled = false;
    (async () => {
      const res = await fetch(`/api/public/quotes/${encodeURIComponent(token)}`);
      if (cancelled) return;
      if (!res.ok) {
        const body = (await res.json().catch(() => null)) as { code?: string } | null;
        setError(body?.code ?? "request_failed");
        return;
      }
      setQuote((await res.json()) as PublicQuote);
    })();
    return () => { cancelled = true; };
  }, [token]);

  async function sign() {
    setSending(true);
    try {
      const res = await fetch(`/api/public/quotes/${encodeURIComponent(token)}/sign`, {
        method: "POST",
        headers: { "Content-Type": "application/json" },
        body: JSON.stringify({ name, rfc, email: email || null, position: position || null, code }),
      });
      if (!res.ok) {
        const body = (await res.json().catch(() => null)) as { code?: string } | null;
        throw new Error(body?.code ?? "request_failed");
      }
      setQuote((await res.json()) as PublicQuote);
    } catch (err) {
      setError((err as Error).message);
    } finally {
      setSending(false);
    }
  }

  async function sendOtp() {
    setSending(true);
    try {
      const res = await fetch(`/api/public/quotes/${encodeURIComponent(token)}/otp`, { method: "POST" });
      if (!res.ok) throw new Error("No se pudo enviar el código");
      setOtpSent(true);
    } catch (err) {
      setError((err as Error).message);
    } finally {
      setSending(false);
    }
  }

  async function reject() {
    if (!window.confirm("¿Rechazar la cotización? Nos pondremos en contacto para ajustarla.")) return;
    setRejecting(true);
    try {
      const res = await fetch(`/api/public/quotes/${encodeURIComponent(token)}/reject`, {
        method: "POST",
        headers: { "Content-Type": "application/json" },
        body: JSON.stringify({ reason: rejectReason }),
      });
      if (!res.ok) {
        const body = (await res.json().catch(() => null)) as { code?: string } | null;
        throw new Error(body?.code === "rejection_reason_required" ? "Escribe el motivo (mínimo 5 caracteres)." : "No se pudo rechazar.");
      }
      setQuote((await res.json()) as PublicQuote);
    } catch (err) {
      setError((err as Error).message);
    } finally {
      setRejecting(false);
    }
  }

  function printContract() {
    const frame = contractFrameRef.current;
    if (frame?.contentWindow) {
      frame.contentWindow.focus();
      frame.contentWindow.print();
    }
  }

  const selectedMilestone = quote?.milestones.find((milestone) => milestone.id === receiptMilestoneId) ?? null;
  const receiptValue = receiptAmount || (selectedMilestone ? String(selectedMilestone.amount) : "");
  const paidTotal = quote?.milestones.filter((milestone) => milestone.status === "paid").reduce((sum, milestone) => sum + milestone.amount, 0) ?? 0;
  const pendingTotal = quote?.milestones.filter((milestone) => milestone.status !== "paid" && milestone.status !== "waived").reduce((sum, milestone) => sum + milestone.amount, 0) ?? 0;

  async function reloadQuote() {
    const res = await fetch(`/api/public/quotes/${encodeURIComponent(token)}`);
    if (res.ok) setQuote((await res.json()) as PublicQuote);
  }

  async function payMilestone(milestoneId: string) {
    setPayingMilestoneId(milestoneId);
    try {
      const res = await fetch(`/api/public/quotes/${encodeURIComponent(token)}/milestones/${milestoneId}/payment`, { method: "POST" });
      if (!res.ok) throw new Error("No se pudo generar el link de pago");
      const body = (await res.json()) as { initPoint?: string };
      if (!body.initPoint) throw new Error("No se pudo generar el link de pago");
      window.location.assign(body.initPoint);
    } catch (err) {
      setError((err as Error).message);
      setPayingMilestoneId(null);
    }
  }

  async function registerReceipt() {
    setSending(true);
    try {
      const amount = Number(receiptValue) || quote?.depositAmount || 0;
      if (receiptFile) {
        const form = new FormData();
        form.append("file", receiptFile);
        form.append("amount", String(amount));
        if (receiptReference) form.append("reference", receiptReference);
        if (receiptMilestoneId) form.append("milestoneId", receiptMilestoneId);
        const fileRes = await fetch(`/api/public/quotes/${encodeURIComponent(token)}/receipt/file`, { method: "POST", body: form });
        if (!fileRes.ok) throw new Error("No se pudo subir el comprobante");
        setReceiptSent(true);
        await reloadQuote();
        return;
      }
      const res = await fetch(`/api/public/quotes/${encodeURIComponent(token)}/receipt`, {
        method: "POST",
        headers: { "Content-Type": "application/json" },
        body: JSON.stringify({ amount, reference: receiptReference || null, link: receiptLink || null, milestoneId: receiptMilestoneId || null }),
      });
      if (!res.ok) throw new Error("No se pudo registrar el comprobante");
      setReceiptSent(true);
      await reloadQuote();
    } catch (err) {
      setError((err as Error).message);
    } finally {
      setSending(false);
    }
  }

  const errorMessage = error === "final_quote_not_found" ? "No encontramos esta cotización."
    : error === "final_quote_client_signed" ? "Ya firmaste esta cotización."
    : error === "invalid_signature_data" ? "Escribe tu nombre y RFC para firmar."
    : error;

  return (
    <main className="mx-auto min-h-screen max-w-3xl px-6 py-16">
      <p className="text-sm uppercase tracking-widest text-[var(--brand-cyan, #0ea5e9)]">GELYX Labs</p>
      <h1 className="mt-2 font-heading text-3xl font-bold">Cotización final</h1>

      {errorMessage && <div role="alert" className="mt-6 rounded-xl border border-red-300 bg-red-50 p-4 text-sm text-red-800">{errorMessage}</div>}
      {!quote && !errorMessage && <p className="mt-6 text-sm text-muted-foreground">Cargando cotización…</p>}

      {quote && (
        <div className="mt-8 space-y-6">
          <div className="rounded-2xl border border-border p-6">
            <div className="flex flex-wrap items-center justify-between gap-2">
              <p className="font-medium">Proyecto: {quote.projectName}</p>
              <span className="rounded-full bg-muted px-3 py-1 text-xs">{statusText[quote.status] ?? quote.status}</span>
            </div>
            <table className="mt-4 w-full text-sm">
              <thead className="text-left text-muted-foreground">
                <tr><th className="py-1">Concepto</th><th className="py-1 text-right">Cant.</th><th className="py-1 text-right">P. unitario</th><th className="py-1 text-right">Importe</th></tr>
              </thead>
              <tbody>
                {items.map((item, index) => (
                  <tr key={index} className="border-t border-border/60">
                    <td className="py-1.5">{item.concept}</td>
                    <td className="py-1.5 text-right">{item.quantity}</td>
                    <td className="py-1.5 text-right">{money(item.unitPrice)}</td>
                    <td className="py-1.5 text-right">{money(item.quantity * item.unitPrice)}</td>
                  </tr>
                ))}
              </tbody>
            </table>
            <dl className="mt-4 space-y-1 text-sm">
              <div className="flex justify-between"><dt className="text-muted-foreground">Subtotal</dt><dd>{money(quote.subtotal)}</dd></div>
              <div className="flex justify-between"><dt className="text-muted-foreground">IVA</dt><dd>{money(quote.tax)}</dd></div>
              <div className="flex justify-between font-semibold"><dt>Total</dt><dd>{money(quote.total)}</dd></div>
              <div className="flex justify-between"><dt className="text-muted-foreground">Anticipo</dt><dd>{money(quote.depositAmount)}</dd></div>
            </dl>
            {quote.conditions && <p className="mt-4 whitespace-pre-wrap text-sm text-muted-foreground">{quote.conditions}</p>}
            {quote.documentHash && <p className="mt-4 break-all text-xs text-muted-foreground">Huella del documento (SHA-256): {quote.documentHash}</p>}
          </div>

          <div className="rounded-2xl border border-border p-6">
            <h2 className="font-heading text-lg font-semibold">{t("title")}</h2>
            <p className="text-sm text-muted-foreground">{t("description")}</p>
            <iframe
              ref={contractFrameRef}
              src={`/api/public/quotes/${encodeURIComponent(token)}/contract`}
              title={t("title")}
              className="mt-4 h-[640px] w-full rounded-xl border border-border bg-white"
            />
            <Button variant="outline" className="mt-3" onClick={printContract}>
              {t("downloadPdf")}
            </Button>
          </div>

          {quote.milestones.length > 0 && (
            <div className="rounded-2xl border border-border p-6">
              <div className="flex flex-wrap items-center justify-between gap-2">
                <h2 className="font-heading text-lg font-semibold">Plan de pagos</h2>
                <p className="text-xs text-muted-foreground">Pagado {money(paidTotal)} · Pendiente {money(pendingTotal)}</p>
              </div>
              <ul className="mt-3 space-y-2 text-sm">
                {quote.milestones.map((milestone) => (
                  <li key={milestone.id} className="flex flex-wrap items-center justify-between gap-2 rounded-lg bg-muted/40 px-3 py-2">
                    <span>{milestone.concept} · {milestone.percentage}%</span>
                    <span className="flex flex-wrap items-center gap-3 font-medium">
                      {money(milestone.amount)}
                      <span className="font-normal text-muted-foreground">{milestoneStatus[milestone.status] ?? milestone.status}</span>
                      {quote.canRegisterReceipt && milestone.status !== "paid" && milestone.status !== "waived" && (
                        <button type="button" className="text-xs font-normal underline" disabled={payingMilestoneId === milestone.id} onClick={() => payMilestone(milestone.id)}>
                          {payingMilestoneId === milestone.id ? "Abriendo…" : "Pagar en línea"}
                        </button>
                      )}
                    </span>
                  </li>
                ))}
              </ul>
            </div>
          )}

          <div className="rounded-2xl border border-border p-6">
            <h2 className="font-heading text-lg font-semibold">Firmas</h2>
            <ul className="mt-3 space-y-2 text-sm">
              {quote.signatures.map((sig, index) => (
                <li key={index} className="rounded-lg bg-muted/40 px-3 py-2">
                  <span className="font-medium">{sig.signerType === "client" ? "Cliente" : "GELYX Labs"}:</span> {sig.signerName}
                  {sig.signerRfc && <span className="text-muted-foreground"> · RFC {sig.signerRfc}</span>}
                  <span className="text-muted-foreground"> · {new Date(sig.signedAt).toLocaleString("es-MX")}</span>
                </li>
              ))}
              {quote.signatures.length === 0 && <li className="text-muted-foreground">Sin firmas aún.</li>}
            </ul>
          </div>

          {quote.canClientSign && (
            <div className="space-y-3 rounded-2xl border border-border p-6">
              <h2 className="font-heading text-lg font-semibold">Firma del cliente</h2>
              <p className="text-sm text-muted-foreground">Al firmar aceptas el alcance, precio y condiciones de esta cotización. Tu firma quedará registrada con fecha, correo, IP y la huella del documento.</p>
              <Input aria-label="Nombre completo" placeholder="Nombre completo" value={name} onChange={(e) => setName(e.target.value)} />
              <Input aria-label="RFC" placeholder="RFC" value={rfc} onChange={(e) => setRfc(e.target.value)} />
              <Input aria-label="Correo electrónico" type="email" placeholder="Correo electrónico" value={email} onChange={(e) => setEmail(e.target.value)} />
              <Input aria-label="Puesto (opcional)" placeholder="Puesto (opcional)" value={position} onChange={(e) => setPosition(e.target.value)} />
              <label className="flex items-center gap-2 text-sm text-muted-foreground">
                <input type="checkbox" checked={accepted} onChange={(e) => setAccepted(e.target.checked)} className="h-4 w-4 rounded border-input" />
                He leído y acepto la cotización, las condiciones y el <a href="/privacidad" target="_blank" rel="noreferrer" className="underline">aviso de privacidad</a>.
              </label>
              <div className="flex flex-wrap items-center gap-2">
                <Button variant="outline" onClick={sendOtp} disabled={sending}>
                  {otpSent ? "Reenviar código" : "Enviar código a mi correo"}
                </Button>
                <Input aria-label="Código de verificación" className="max-w-40" placeholder="Código de 6 dígitos" value={code} onChange={(e) => setCode(e.target.value)} />
              </div>
              {otpSent && <p className="text-xs text-muted-foreground">Revisa tu correo: el código vence en 10 minutos.</p>}
              <Button onClick={sign} disabled={sending || !accepted || !name.trim() || !rfc.trim() || !code.trim()}>
                {sending ? "Firmando…" : "Firmar digitalmente"}
              </Button>
            </div>
          )}

          {quote.status === "rejected" && (
            <div className="rounded-2xl border border-red-200 bg-red-50 p-6 text-sm text-red-800">
              <p className="font-medium">Cotización rechazada</p>
              {quote.rejectionReason && <p className="mt-1">Motivo: {quote.rejectionReason}</p>}
              <p className="mt-1">Nos pondremos en contacto para ajustar la propuesta.</p>
            </div>
          )}

          {quote.canClientReject && (
            <div className="space-y-3 rounded-2xl border border-border p-6">
              <h2 className="font-heading text-lg font-semibold">¿No estás de acuerdo?</h2>
              <p className="text-sm text-muted-foreground">Rechaza la cotización y te contactaremos para ajustarla.</p>
              <Input placeholder="Motivo del rechazo" value={rejectReason} onChange={(e) => setRejectReason(e.target.value)} />
              <Button variant="outline" onClick={reject} disabled={rejecting}>{rejecting ? "Enviando…" : "Rechazar cotización"}</Button>
            </div>
          )}

          {quote.canRegisterReceipt && (
            <div className="space-y-3 rounded-2xl border border-border p-6">
              <h2 className="font-heading text-lg font-semibold">Datos de transferencia</h2>
              {quote.bankLines.length > 0 ? (
                <ul className="text-sm">
                  {quote.bankLines.map((line) => <li key={line}>{line}</li>)}
                </ul>
              ) : (
                <p className="text-sm text-muted-foreground">Recibirás los datos de transferencia por correo.</p>
              )}
              <p className="text-sm text-muted-foreground">Anticipo: <span className="font-medium text-foreground">{money(quote.depositAmount)}</span></p>
              {receiptSent ? (
                <p className="rounded-lg bg-emerald-50 p-3 text-sm text-emerald-800">¡Gracias! Recibimos tu comprobante y lo revisaremos.</p>
              ) : (
                <>
                  {quote.milestones.length > 0 && (
                    <label className="block text-sm">
                      <span className="text-muted-foreground">¿Qué hito pagas?</span>
                      <select
                        className="mt-1 w-full rounded-md border border-input bg-background px-3 py-2 text-sm"
                        value={receiptMilestoneId}
                        onChange={(e) => {
                          setReceiptMilestoneId(e.target.value);
                          const milestone = quote.milestones.find((item) => item.id === e.target.value);
                          setReceiptAmount(milestone ? String(milestone.amount) : "");
                        }}
                      >
                        <option value="">Anticipo / pago general</option>
                        {quote.milestones.filter((milestone) => milestone.status !== "paid" && milestone.status !== "waived").map((milestone) => (
                          <option key={milestone.id} value={milestone.id}>{milestone.concept} · {money(milestone.amount)} · {milestoneStatus[milestone.status] ?? milestone.status}</option>
                        ))}
                      </select>
                    </label>
                  )}
                  <Input placeholder="Monto transferido" value={receiptValue} onChange={(e) => setReceiptAmount(e.target.value)} />
                  <Input placeholder="Referencia o folio" value={receiptReference} onChange={(e) => setReceiptReference(e.target.value)} />
                  <Input placeholder="Link de tu comprobante (Drive, etc.)" value={receiptLink} onChange={(e) => setReceiptLink(e.target.value)} />
                  <label className="block text-sm text-muted-foreground">
                    O sube tu comprobante (PDF, PNG, JPG o WebP hasta 5 MB):
                    <input type="file" accept=".pdf,.png,.jpg,.jpeg,.webp" onChange={(e) => setReceiptFile(e.target.files?.[0] ?? null)} className="mt-1 block text-xs" />
                  </label>
                  <Button variant="outline" onClick={registerReceipt} disabled={sending}>Registrar comprobante</Button>
                </>
              )}
            </div>
          )}
        </div>
      )}
    </main>
  );
}
