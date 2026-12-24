"use client";

import { useCallback, useEffect, useMemo, useRef, useState } from "react";
import { useLocale, useTranslations } from "next-intl";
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
  estimatedDeliveryAt?: string | null;
};

const money = (n: number) => n.toLocaleString("es-MX", { style: "currency", currency: "MXN" });

export default function FirmaPage() {
  const t = useTranslations("contract");
  const errors = useTranslations("errors");
  const locale = useLocale();
  const params = useParams<{ token: string }>();
  const token = params.token;
  const [quote, setQuote] = useState<PublicQuote | null>(null);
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
  const contractFrameRef = useRef<HTMLIFrameElement | null>(null);

  const items = useMemo<QuoteItem[]>(() => {
    try { return JSON.parse(quote?.itemsJson ?? "[]") as QuoteItem[]; } catch { return []; }
  }, [quote]);

  const statusText: Record<string, string> = {
    draft: t("status.draft"),
    sent: t("status.sent"),
    signed_by_client: t("status.signed_by_client"),
    signed_both: t("status.signed_both"),
    superseded: t("status.superseded"),
    rejected: t("status.rejected"),
  };
  const milestoneStatusText: Record<string, string> = {
    pending: t("milestone.pending"),
    due: t("milestone.due"),
    submitted: t("milestone.submitted"),
    paid: t("milestone.paid"),
    waived: t("milestone.waived"),
    overdue: t("milestone.overdue"),
  };

  const translateError = useCallback((code?: string | null): string => {
    if (code && errors.has(code)) return errors(code);
    return errors("generic");
  }, [errors]);

  useEffect(() => {
    let cancelled = false;
    (async () => {
      try {
        const res = await fetch(`/api/public/quotes/${encodeURIComponent(token)}`);
        if (cancelled) return;
        if (!res.ok) {
          const body = (await res.json().catch(() => null)) as { code?: string } | null;
          setError(translateError(body?.code));
          return;
        }
        setQuote((await res.json()) as PublicQuote);
      } catch {
        if (!cancelled) setError(translateError("request_failed"));
      }
    })();
    return () => { cancelled = true; };
  }, [token, translateError]);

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
        throw new Error(translateError(body?.code));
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
      if (!res.ok) throw new Error(t("otpSendFailed"));
      setOtpSent(true);
    } catch (err) {
      setError((err as Error).message);
    } finally {
      setSending(false);
    }
  }

  async function reject() {
    if (!window.confirm(t("rejectConfirm"))) return;
    setRejecting(true);
    try {
      const res = await fetch(`/api/public/quotes/${encodeURIComponent(token)}/reject`, {
        method: "POST",
        headers: { "Content-Type": "application/json" },
        body: JSON.stringify({ reason: rejectReason }),
      });
      if (!res.ok) {
        const body = (await res.json().catch(() => null)) as { code?: string } | null;
        throw new Error(body?.code === "rejection_reason_required" ? t("rejectionReasonRequired") : t("rejectFailed"));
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

  function openPrintable() {
    window.open(`/api/public/quotes/${encodeURIComponent(token)}/contract`, "_blank", "noopener");
  }

  const selectedMilestone = quote?.milestones.find((milestone) => milestone.id === receiptMilestoneId) ?? null;
  const receiptValue = receiptAmount || (selectedMilestone ? String(selectedMilestone.amount) : "");
  const paidTotal = quote?.milestones.filter((milestone) => milestone.status === "paid").reduce((sum, milestone) => sum + milestone.amount, 0) ?? 0;
  const pendingTotal = quote?.milestones.filter((milestone) => milestone.status !== "paid" && milestone.status !== "waived").reduce((sum, milestone) => sum + milestone.amount, 0) ?? 0;
  const estimatedDelivery = quote?.estimatedDeliveryAt ? new Date(quote.estimatedDeliveryAt) : null;

  async function reloadQuote() {
    const res = await fetch(`/api/public/quotes/${encodeURIComponent(token)}`);
    if (res.ok) setQuote((await res.json()) as PublicQuote);
  }

  async function payMilestone(milestoneId: string) {
    setPayingMilestoneId(milestoneId);
    try {
      const res = await fetch(`/api/public/quotes/${encodeURIComponent(token)}/milestones/${milestoneId}/payment`, { method: "POST" });
      if (!res.ok) throw new Error(t("paymentLinkFailed"));
      const body = await res.json().catch(() => null) as { initPoint?: string } | null;
      if (!body?.initPoint) throw new Error(t("paymentLinkFailed"));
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
        if (!fileRes.ok) throw new Error(t("receiptUploadFailed"));
        setReceiptSent(true);
        await reloadQuote();
        return;
      }
      const res = await fetch(`/api/public/quotes/${encodeURIComponent(token)}/receipt`, {
        method: "POST",
        headers: { "Content-Type": "application/json" },
        body: JSON.stringify({ amount, reference: receiptReference || null, link: receiptLink || null, milestoneId: receiptMilestoneId || null }),
      });
      if (!res.ok) throw new Error(t("receiptRegisterFailed"));
      setReceiptSent(true);
      await reloadQuote();
    } catch (err) {
      setError((err as Error).message);
    } finally {
      setSending(false);
    }
  }

  return (
    <main className="mx-auto min-h-screen max-w-3xl px-6 py-16">
      <p className="text-sm uppercase tracking-widest text-[var(--brand-cyan, #0ea5e9)]">GELYX Labs</p>
      <h1 className="mt-2 font-heading text-3xl font-bold">{t("quoteTitle")}</h1>

      {error && <div role="alert" className="mt-6 rounded-xl border border-red-300 bg-red-50 p-4 text-sm text-red-800">{error}</div>}
      {!quote && !error && <p className="mt-6 text-sm text-muted-foreground">{t("loading")}</p>}

      {quote && (
        <div className="mt-8 space-y-6">
          <div className="rounded-2xl border border-border p-6">
            <div className="flex flex-wrap items-center justify-between gap-2">
              <p className="font-medium">{t("project")} {quote.projectName}</p>
              <span className="rounded-full bg-muted px-3 py-1 text-xs">{statusText[quote.status] ?? quote.status}</span>
            </div>
            <table className="mt-4 w-full text-sm">
              <thead className="text-left text-muted-foreground">
                <tr><th className="py-1">{t("concept")}</th><th className="py-1 text-right">{t("qty")}</th><th className="py-1 text-right">{t("unitPrice")}</th><th className="py-1 text-right">{t("amount")}</th></tr>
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
              <div className="flex justify-between"><dt className="text-muted-foreground">{t("subtotal")}</dt><dd>{money(quote.subtotal)}</dd></div>
              <div className="flex justify-between"><dt className="text-muted-foreground">{t("vat")}</dt><dd>{money(quote.tax)}</dd></div>
              <div className="flex justify-between font-semibold"><dt>{t("total")}</dt><dd>{money(quote.total)}</dd></div>
              <div className="flex justify-between"><dt className="text-muted-foreground">{t("deposit")}</dt><dd>{money(quote.depositAmount)}</dd></div>
            </dl>
            {quote.conditions && <p className="mt-4 whitespace-pre-wrap text-sm text-muted-foreground">{quote.conditions}</p>}
            {quote.documentHash && <p className="mt-4 break-all text-xs text-muted-foreground">{t("documentHash")} {quote.documentHash}</p>}
            {estimatedDelivery && (
              <p className="mt-2 text-sm text-muted-foreground">{t("estimatedDelivery")} {estimatedDelivery.toLocaleDateString(locale)}</p>
            )}
          </div>

          <div className="rounded-2xl border border-border p-6">
            <h2 className="font-heading text-lg font-semibold">{t("contractTitle")}</h2>
            <p className="text-sm text-muted-foreground">{t("description")}</p>
            <iframe
              ref={contractFrameRef}
              src={`/api/public/quotes/${encodeURIComponent(token)}/contract`}
              title={t("contractTitle")}
              className="mt-4 h-[640px] w-full rounded-xl border border-border bg-white"
            />
            <div className="mt-3 flex flex-wrap gap-2">
              <Button variant="outline" onClick={printContract}>{t("printContract")}</Button>
              <Button variant="outline" onClick={openPrintable}>{t("openPrintable")}</Button>
            </div>
          </div>

          {quote.milestones.length > 0 && (
            <div className="rounded-2xl border border-border p-6">
              <h2 className="font-heading text-lg font-semibold">{t("paymentPlan")}</h2>
              <p className="text-xs text-muted-foreground">{t("paidPending", { paid: money(paidTotal), pending: money(pendingTotal) })}</p>
              <ul className="mt-3 space-y-2 text-sm">
                {quote.milestones.map((milestone) => (
                  <li key={milestone.id} className="flex flex-wrap items-center justify-between gap-2 rounded-lg bg-muted/40 px-3 py-2">
                    <span>{milestone.concept} · {milestone.percentage}%</span>
                    <span className="flex flex-wrap items-center gap-3 font-medium">
                      {money(milestone.amount)}
                      <span className="font-normal text-muted-foreground">{milestoneStatusText[milestone.status] ?? milestone.status}</span>
                      {quote.canRegisterReceipt && milestone.status !== "paid" && milestone.status !== "waived" && (
                        <button type="button" className="text-xs font-normal underline" disabled={payingMilestoneId === milestone.id} onClick={() => payMilestone(milestone.id)}>
                          {payingMilestoneId === milestone.id ? t("opening") : t("payOnline")}
                        </button>
                      )}
                    </span>
                  </li>
                ))}
              </ul>
            </div>
          )}

          <div className="rounded-2xl border border-border p-6">
            <h2 className="font-heading text-lg font-semibold">{t("signatures")}</h2>
            <ul className="mt-3 space-y-2 text-sm">
              {quote.signatures.map((sig, index) => (
                <li key={index} className="rounded-lg bg-muted/40 px-3 py-2">
                  <span className="font-medium">{sig.signerType === "client" ? t("signerClient") : "GELYX Labs"}:</span> {sig.signerName}
                  {sig.signerRfc && <span className="text-muted-foreground"> · RFC {sig.signerRfc}</span>}
                  <span className="text-muted-foreground"> · {new Date(sig.signedAt).toLocaleString(locale)}</span>
                </li>
              ))}
              {quote.signatures.length === 0 && <li className="text-muted-foreground">{t("noSignatures")}</li>}
            </ul>
          </div>

          {quote.canClientSign && (
            <div className="space-y-3 rounded-2xl border border-border p-6">
              <h2 className="font-heading text-lg font-semibold">{t("clientSignature")}</h2>
              <p className="text-sm text-muted-foreground">{t("clientSignatureHint")}</p>
              <Input aria-label={t("fullName")} placeholder={t("fullName")} value={name} onChange={(e) => setName(e.target.value)} />
              <Input aria-label={t("rfc")} placeholder={t("rfc")} value={rfc} onChange={(e) => setRfc(e.target.value)} />
              <Input aria-label={t("email")} type="email" placeholder={t("email")} value={email} onChange={(e) => setEmail(e.target.value)} />
              <Input aria-label={t("position")} placeholder={t("position")} value={position} onChange={(e) => setPosition(e.target.value)} />
              <label className="flex items-center gap-2 text-sm text-muted-foreground">
                <input type="checkbox" checked={accepted} onChange={(e) => setAccepted(e.target.checked)} className="h-4 w-4 rounded border-input" />
                {t("acceptTerms")} <a href="/privacidad" target="_blank" rel="noreferrer" className="underline">{t("privacyNotice")}</a>.
              </label>
              <div className="flex flex-wrap items-center gap-2">
                <Button variant="outline" onClick={sendOtp} disabled={sending}>
                  {otpSent ? t("resendOtp") : t("sendOtp")}
                </Button>
                <Input aria-label={t("otpCode")} className="max-w-40" placeholder={t("otpCodePlaceholder")} value={code} onChange={(e) => setCode(e.target.value)} />
              </div>
              {otpSent && <p className="text-xs text-muted-foreground">{t("otpHint")}</p>}
              <Button onClick={sign} disabled={sending || !accepted || !name.trim() || !rfc.trim() || !code.trim()}>
                {sending ? t("signing") : t("signDigitally")}
              </Button>
            </div>
          )}

          {quote.status === "rejected" && (
            <div className="rounded-2xl border border-red-200 bg-red-50 p-6 text-sm text-red-800">
              <p className="font-medium">{t("rejectedTitle")}</p>
              {quote.rejectionReason && <p className="mt-1">{t("rejectedReason")} {quote.rejectionReason}</p>}
              <p className="mt-1">{t("rejectedHint")}</p>
            </div>
          )}

          {quote.canClientReject && (
            <div className="space-y-3 rounded-2xl border border-border p-6">
              <h2 className="font-heading text-lg font-semibold">{t("notAgreed")}</h2>
              <p className="text-sm text-muted-foreground">{t("rejectHint")}</p>
              <Input placeholder={t("rejectReason")} value={rejectReason} onChange={(e) => setRejectReason(e.target.value)} />
              <Button variant="outline" onClick={reject} disabled={rejecting}>{rejecting ? t("sending") : t("reject")}</Button>
            </div>
          )}

          {quote.canRegisterReceipt && (
            <div className="space-y-3 rounded-2xl border border-border p-6">
              <h2 className="font-heading text-lg font-semibold">{t("bankDetails")}</h2>
              {quote.bankLines.length > 0 ? (
                <ul className="text-sm">
                  {quote.bankLines.map((line) => <li key={line}>{line}</li>)}
                </ul>
              ) : (
                <p className="text-sm text-muted-foreground">{t("bankFallback")}</p>
              )}
              <p className="text-sm text-muted-foreground">{t("transferAmount")} <span className="font-medium text-foreground">{money(quote.depositAmount)}</span></p>
              {receiptSent ? (
                <p className="rounded-lg bg-emerald-50 p-3 text-sm text-emerald-800">{t("receiptThanks")}</p>
              ) : (
                <>
                  {quote.milestones.length > 0 && (
                    <label className="block text-sm">
                      <span className="text-muted-foreground">{t("whichMilestone")}</span>
                      <select
                        className="mt-1 w-full rounded-md border border-input bg-background px-3 py-2 text-sm"
                        value={receiptMilestoneId}
                        onChange={(e) => {
                          setReceiptMilestoneId(e.target.value);
                          const milestone = quote.milestones.find((item) => item.id === e.target.value);
                          setReceiptAmount(milestone ? String(milestone.amount) : "");
                        }}
                      >
                        <option value="">{t("generalDeposit")}</option>
                        {quote.milestones.filter((milestone) => milestone.status !== "paid" && milestone.status !== "waived").map((milestone) => (
                          <option key={milestone.id} value={milestone.id}>{milestone.concept} · {money(milestone.amount)} · {milestoneStatusText[milestone.status] ?? milestone.status}</option>
                        ))}
                      </select>
                    </label>
                  )}
                  <Input placeholder={t("transferAmount")} value={receiptValue} onChange={(e) => setReceiptAmount(e.target.value)} />
                  <Input placeholder={t("reference")} value={receiptReference} onChange={(e) => setReceiptReference(e.target.value)} />
                  <Input placeholder={t("receiptLink")} value={receiptLink} onChange={(e) => setReceiptLink(e.target.value)} />
                  <label className="block text-sm text-muted-foreground">
                    {t("uploadReceipt")}
                    <input type="file" accept=".pdf,.png,.jpg,.jpeg,.webp" onChange={(e) => setReceiptFile(e.target.files?.[0] ?? null)} className="mt-1 block text-xs" />
                  </label>
                  <Button variant="outline" onClick={registerReceipt} disabled={sending}>{t("registerReceipt")}</Button>
                </>
              )}
            </div>
          )}
        </div>
      )}
    </main>
  );
}
