"use client";

import { useRouter } from "next/navigation";
import { useState, type FormEvent } from "react";
import { Button } from "@/components/ui/button";
import { Input } from "@/components/ui/input";
import { fetchBff } from "@/lib/api/browser-client";
import { notify } from "@/lib/notify";

export type PortalMilestone = {
  id: string;
  concept: string;
  percentage: number;
  amount: number;
  status: string;
  dueAt: string | null;
  paidAt: string | null;
};

const milestoneStatus: Record<string, string> = {
  pending: "Pendiente",
  due: "Por pagar",
  submitted: "Comprobante enviado",
  paid: "Pagado",
  waived: "Condonado",
  overdue: "Vencido",
};

const money = (value: number) => value.toLocaleString("es-MX", { style: "currency", currency: "MXN" });

export function PortalPaymentPlan({ projectId, milestones, canPay }: { projectId: string; milestones: PortalMilestone[]; canPay: boolean }) {
  const router = useRouter();
  const [milestoneId, setMilestoneId] = useState("");
  const [amount, setAmount] = useState("");
  const [reference, setReference] = useState("");
  const [file, setFile] = useState<File | null>(null);
  const [sending, setSending] = useState(false);
  const [payingMilestoneId, setPayingMilestoneId] = useState<string | null>(null);

  const paidTotal = milestones.filter((milestone) => milestone.status === "paid").reduce((sum, milestone) => sum + milestone.amount, 0);
  const pendingTotal = milestones.filter((milestone) => milestone.status !== "paid" && milestone.status !== "waived").reduce((sum, milestone) => sum + milestone.amount, 0);
  const openMilestones = milestones.filter((milestone) => milestone.status !== "paid" && milestone.status !== "waived");

  async function payMilestone(milestoneId: string) {
    setPayingMilestoneId(milestoneId);
    try {
      const response = await fetchBff(`/api/portal/projects/${projectId}/milestones/${milestoneId}/payment`, { method: "POST" });
      if (!response.ok) throw new Error("No se pudo generar el link de pago");
      const body = (await response.json()) as { initPoint?: string };
      if (!body.initPoint) throw new Error("No se pudo generar el link de pago");
      window.location.assign(body.initPoint);
    } catch (error) {
      notify.error(error);
      setPayingMilestoneId(null);
    }
  }

  async function submit(event: FormEvent) {
    event.preventDefault();
    setSending(true);
    try {
      const form = new FormData();
      form.append("milestoneId", milestoneId);
      form.append("amount", amount);
      if (reference) form.append("reference", reference);
      if (file) form.append("file", file);
      const response = await fetchBff(`/api/portal/projects/${projectId}/receipts`, { method: "POST", body: form });
      if (!response.ok) throw new Error("No se pudo registrar el comprobante");
      notify.success("Comprobante enviado. Lo revisaremos pronto.");
      setMilestoneId("");
      setAmount("");
      setReference("");
      setFile(null);
      router.refresh();
    } catch (error) {
      notify.error(error);
    } finally {
      setSending(false);
    }
  }

  return (
    <div className="mt-4 space-y-3">
      <div className="flex flex-wrap items-center justify-between gap-2 text-xs text-muted-foreground">
        <span className="font-medium text-foreground">Plan de pagos</span>
        {milestones.length > 0 && <span>Pagado {money(paidTotal)} · Pendiente {money(pendingTotal)}</span>}
      </div>
      <ul className="space-y-1 text-sm">
        {milestones.map((milestone) => (
          <li key={milestone.id} className="flex flex-wrap items-center justify-between gap-2 rounded-lg bg-muted/40 px-3 py-1.5">
            <span>{milestone.concept} · {milestone.percentage}%</span>
            <span className="flex flex-wrap items-center gap-2">
              {money(milestone.amount)}
              <span className="text-muted-foreground">· {milestoneStatus[milestone.status] ?? milestone.status}</span>
              {milestone.dueAt && <span className="text-muted-foreground">· vence {new Date(milestone.dueAt).toLocaleDateString("es-MX")}</span>}
              {canPay && milestone.status !== "paid" && milestone.status !== "waived" && (
                <button type="button" className="text-xs underline" disabled={payingMilestoneId === milestone.id} onClick={() => payMilestone(milestone.id)}>
                  {payingMilestoneId === milestone.id ? "Abriendo…" : "Pagar en línea"}
                </button>
              )}
            </span>
          </li>
        ))}
        {milestones.length === 0 && <li className="text-muted-foreground">Aún no hay hitos de pago para este proyecto.</li>}
      </ul>
      {canPay && openMilestones.length > 0 && (
        <form onSubmit={submit} className="grid gap-2 rounded-xl border border-border/60 p-3 sm:grid-cols-2">
          <label className="text-sm">
            <span className="text-muted-foreground">Hito</span>
            <select
              className="mt-1 w-full rounded-md border border-input bg-background px-3 py-2 text-sm"
              value={milestoneId}
              required
              onChange={(event) => {
                setMilestoneId(event.target.value);
                const milestone = milestones.find((item) => item.id === event.target.value);
                setAmount(milestone ? String(milestone.amount) : "");
              }}
            >
              <option value="">Selecciona un hito</option>
              {openMilestones.map((milestone) => (
                <option key={milestone.id} value={milestone.id}>{milestone.concept} · {money(milestone.amount)}</option>
              ))}
            </select>
          </label>
          <label className="text-sm">
            <span className="text-muted-foreground">Monto transferido</span>
            <Input className="mt-1" inputMode="decimal" value={amount} onChange={(event) => setAmount(event.target.value)} />
          </label>
          <label className="text-sm">
            <span className="text-muted-foreground">Referencia o folio</span>
            <Input className="mt-1" value={reference} onChange={(event) => setReference(event.target.value)} />
          </label>
          <label className="text-sm">
            <span className="text-muted-foreground">Comprobante (PDF o imagen, opcional)</span>
            <input className="mt-1 block text-xs" type="file" accept=".pdf,.png,.jpg,.jpeg,.webp" onChange={(event) => setFile(event.target.files?.[0] ?? null)} />
          </label>
          <div className="sm:col-span-2">
            <Button type="submit" size="sm" disabled={sending || !milestoneId}>{sending ? "Enviando…" : "Registrar comprobante"}</Button>
          </div>
        </form>
      )}
    </div>
  );
}
