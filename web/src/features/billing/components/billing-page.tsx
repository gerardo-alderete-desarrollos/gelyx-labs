"use client";

import { useEffect, useState } from "react";
import { useTranslations } from "next-intl";
import { Button } from "@/components/ui/button";
import { notify } from "@/lib/notify";
import { billingService } from "../services/billing.service";
import type { Invoice } from "../types/billing.types";

const statusLabels: Record<string, string> = {
  draft: "Borrador",
  stamped: "Timbrada",
  cancelled: "Cancelada",
  error: "Error",
};

const money = (n: number) => n.toLocaleString("es-MX", { style: "currency", currency: "MXN" });

export function BillingPage() {
  const t = useTranslations("billing");
  const [invoices, setInvoices] = useState<Invoice[]>([]);
  const [loading, setLoading] = useState(true);
  const [error, setError] = useState(false);

  async function load() {
    try {
      setInvoices(await billingService.getInvoices());
      setError(false);
    } catch {
      setError(true);
    } finally {
      setLoading(false);
    }
  }

  useEffect(() => {
    let cancelled = false;
    (async () => {
      try {
        const data = await billingService.getInvoices();
        if (!cancelled) {
          setInvoices(data);
          setError(false);
        }
      } catch {
        if (!cancelled) setError(true);
      } finally {
        if (!cancelled) setLoading(false);
      }
    })();
    return () => { cancelled = true; };
  }, []);

  async function cancel(invoice: Invoice) {
    const reason = window.prompt(t("cancelPrompt"), "02");
    if (!reason) return;
    try {
      await billingService.cancelInvoice(invoice.id, reason);
      notify.success(t("cancelled"));
      await load();
    } catch {
      notify.error(t("cancelError"));
    }
  }

  return (
    <div className="space-y-6">
      <div>
        <h1 className="font-heading text-2xl font-bold">{t("title")}</h1>
        <p className="text-sm text-muted-foreground">{t("description")}</p>
      </div>

      <div className="overflow-x-auto rounded-2xl border border-border bg-card">
        <table className="w-full text-sm">
          <thead className="border-b border-border bg-muted/40 text-left">
            <tr>
              <th className="px-4 py-3">{t("folio")}</th>
              <th className="px-4 py-3">{t("receiver")}</th>
              <th className="px-4 py-3">{t("total")}</th>
              <th className="px-4 py-3">{t("status")}</th>
              <th className="px-4 py-3">{t("createdAt")}</th>
              <th className="px-4 py-3">{t("actions")}</th>
            </tr>
          </thead>
          <tbody>
            {invoices.map((invoice) => (
              <tr key={invoice.id} className="border-b border-border/60">
                <td className="px-4 py-3 font-medium">
                  {invoice.series}-{invoice.folio}
                  {invoice.uuid && <span className="block max-w-52 break-all text-xs text-muted-foreground">{invoice.uuid}</span>}
                </td>
                <td className="px-4 py-3">
                  {invoice.receiverName}
                  <span className="block text-xs text-muted-foreground">{invoice.receiverRfc}</span>
                </td>
                <td className="px-4 py-3">{money(invoice.total)}</td>
                <td className="px-4 py-3">
                  <span className={`rounded-full px-2 py-0.5 text-xs ${invoice.status === "stamped" ? "bg-emerald-100 text-emerald-800" : invoice.status === "cancelled" ? "bg-red-100 text-red-800" : "bg-muted text-muted-foreground"}`}>
                    {statusLabels[invoice.status] ?? invoice.status}
                  </span>
                </td>
                <td className="px-4 py-3">{new Date(invoice.createdAt).toLocaleDateString("es-MX")}</td>
                <td className="px-4 py-3">
                  <span className="flex flex-wrap gap-2">
                    {invoice.status === "stamped" && (
                      <>
                        <a className="text-xs text-sky-700 hover:underline" href={`/api/billing/invoices/${invoice.id}/xml`} target="_blank" rel="noreferrer">{t("xml")}</a>
                        <button type="button" className="text-xs text-red-600 hover:underline" onClick={() => cancel(invoice)}>{t("cancel")}</button>
                      </>
                    )}
                  </span>
                </td>
              </tr>
            ))}
            {!loading && invoices.length === 0 && (
              <tr><td colSpan={6} className="px-4 py-8 text-center text-muted-foreground">{t("empty")}</td></tr>
            )}
            {loading && (
              <tr><td colSpan={6} className="px-4 py-8 text-center text-muted-foreground">{t("loading")}</td></tr>
            )}
          </tbody>
        </table>
      </div>

      {error && (
        <div className="flex items-center justify-between gap-2 rounded-xl border border-destructive/30 bg-card p-4 text-sm">
          <span className="text-destructive">{t("loadError")}</span>
          <Button size="sm" variant="outline" onClick={() => { setLoading(true); void load(); }}>{t("retry")}</Button>
        </div>
      )}
    </div>
  );
}
