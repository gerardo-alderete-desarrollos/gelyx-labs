import type { BusinessMetrics } from "@/features/dashboard/types/business-metrics";
import { useTranslations } from "next-intl";

const MONTH_LABELS = ["ene", "feb", "mar", "abr", "may", "jun", "jul", "ago", "sep", "oct", "nov", "dic"];

const monthLabel = (value: string) => {
  const [, month] = value.split("-");
  return MONTH_LABELS[Number(month) - 1] ?? value;
};

export function LeadsChart({ metrics }: { metrics: BusinessMetrics }) {
  const t = useTranslations("pages.dashboard.metrics");
  const data = metrics.leadsByMonth ?? [];
  if (data.length === 0) return null;
  const max = Math.max(1, ...data.map((item) => item.count));

  return (
    <div className="rounded-2xl border border-border bg-card p-5">
      <p className="text-sm text-muted-foreground">{t("leadsLastMonths")}</p>
      <div className="mt-4 flex h-40 items-end gap-3">
        {data.map((item) => (
          <div key={item.month} className="flex h-full flex-1 flex-col items-center justify-end gap-1">
            <span className="text-xs font-medium">{item.count}</span>
            <div className="w-full rounded-t-md bg-[var(--brand-cyan)]/70" style={{ height: `${Math.max(4, (item.count / max) * 100)}%` }} />
            <span className="text-xs capitalize text-muted-foreground">{monthLabel(item.month)}</span>
          </div>
        ))}
      </div>
    </div>
  );
}
