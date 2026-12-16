"use client";

import { useState } from "react";
import { useTranslations } from "next-intl";
import { Button } from "@/components/ui/button";
import { Input } from "@/components/ui/input";
import { parsePaymentPlan, paymentPlanProjectStatuses, serializePaymentPlan, type PaymentPlanItem } from "@/features/settings/lib/payment-plan";
import { notify } from "@/lib/notify";

export function PaymentPlanTemplateEditor({ value, disabled, onSave }: { value: unknown; disabled: boolean; onSave: (json: string) => void }) {
  const t = useTranslations("settings");
  const [plan, setPlan] = useState<PaymentPlanItem[]>(() => parsePaymentPlan(value));
  const sum = plan.reduce((acc, item) => acc + (Number(item.percentage) || 0), 0);

  const update = (index: number, patch: Partial<PaymentPlanItem>) =>
    setPlan((prev) => prev.map((item, i) => (i === index ? { ...item, ...patch } : item)));

  const save = () => {
    const clean = serializePaymentPlan(plan);
    if (clean.length === 0 || Math.abs(clean.reduce((acc, item) => acc + item.percentage, 0) - 100) > 0.5) {
      notify.error(t("paymentsInvalid"));
      return;
    }
    onSave(JSON.stringify(clean));
  };

  return (
    <div className="space-y-3">
      <span className="text-sm font-medium">{t("paymentsTemplate")}</span>
      {plan.map((item, index) => (
        <div key={index} className="grid gap-2 sm:grid-cols-[1fr_90px_150px_170px_auto]">
          <Input aria-label={t("paymentsConcept")} placeholder={t("paymentsConcept")} value={item.concept} disabled={disabled} onChange={(event) => update(index, { concept: event.target.value })} />
          <Input aria-label={t("paymentsPercentage")} type="number" min={0} max={100} placeholder="%" value={item.percentage} disabled={disabled} onChange={(event) => update(index, { percentage: Number(event.target.value) || 0 })} />
          <select className="h-9 rounded-md border bg-background px-3 text-sm" aria-label={t("paymentsTrigger")} value={item.triggerType} disabled={disabled} onChange={(event) => update(index, { triggerType: event.target.value, triggerStatus: event.target.value === "status" ? (item.triggerStatus ?? "accepted") : null })}>
            <option value="status">{t("paymentsTriggerStatusOption")}</option>
            <option value="date">{t("paymentsTriggerDateOption")}</option>
            <option value="manual">{t("paymentsTriggerManualOption")}</option>
          </select>
          {item.triggerType === "status" ? (
            <select className="h-9 rounded-md border bg-background px-3 text-sm" aria-label={t("paymentsProjectStatus")} value={item.triggerStatus ?? ""} disabled={disabled} onChange={(event) => update(index, { triggerStatus: event.target.value || null })}>
              <option value="">{t("paymentsProjectStatus")}</option>
              {paymentPlanProjectStatuses.map((status) => <option key={status} value={status}>{status}</option>)}
            </select>
          ) : <span className="self-center text-xs text-muted-foreground">{item.triggerType === "date" ? t("paymentsTriggerDateHint") : t("paymentsTriggerManualHint")}</span>}
          <Button type="button" size="sm" variant="ghost" disabled={disabled || plan.length === 1} onClick={() => setPlan((prev) => prev.filter((_, i) => i !== index))}>{t("paymentsRemove")}</Button>
        </div>
      ))}
      <div className="flex flex-wrap items-center gap-2">
        <Button type="button" size="sm" variant="outline" disabled={disabled} onClick={() => setPlan((prev) => [...prev, { concept: "", percentage: 0, triggerType: "manual", triggerStatus: null }])}>{t("paymentsAddMilestone")}</Button>
        <Button type="button" size="sm" disabled={disabled} onClick={save}>{t("paymentsSave")}</Button>
        <span className={`text-xs ${Math.abs(sum - 100) > 0.5 ? "text-destructive" : "text-muted-foreground"}`}>{t("paymentsTotal", { sum: sum.toFixed(2) })}</span>
      </div>
    </div>
  );
}
