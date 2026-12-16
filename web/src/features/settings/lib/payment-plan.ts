export type PaymentPlanItem = { concept: string; percentage: number; triggerType: string; triggerStatus: string | null };

export const fallbackPaymentPlan: PaymentPlanItem[] = [
  { concept: "Anticipo al iniciar", percentage: 50, triggerType: "status", triggerStatus: "accepted" },
  { concept: "Avance en primera revisión", percentage: 30, triggerType: "status", triggerStatus: "first_review" },
  { concept: "Entrega final", percentage: 20, triggerType: "status", triggerStatus: "delivery" },
];

export const paymentPlanProjectStatuses = ["quoted", "accepted", "intake", "in_development", "first_review", "delivery", "done", "support"];

export function parsePaymentPlan(raw: unknown): PaymentPlanItem[] {
  if (typeof raw !== "string") return fallbackPaymentPlan;
  try {
    const parsed = JSON.parse(raw) as PaymentPlanItem[];
    if (!Array.isArray(parsed) || parsed.length === 0) return fallbackPaymentPlan;
    return parsed.map((item) => ({
      concept: String(item.concept ?? ""),
      percentage: Number(item.percentage) || 0,
      triggerType: item.triggerType === "status" || item.triggerType === "date" ? item.triggerType : "manual",
      triggerStatus: item.triggerStatus ?? null,
    }));
  } catch {
    return fallbackPaymentPlan;
  }
}

export function serializePaymentPlan(plan: PaymentPlanItem[]): PaymentPlanItem[] {
  return plan
    .filter((item) => item.concept.trim() && item.percentage > 0)
    .map((item) => ({
      concept: item.concept.trim(),
      percentage: Number(item.percentage),
      triggerType: item.triggerType,
      triggerStatus: item.triggerType === "status" ? item.triggerStatus : null,
    }));
}
