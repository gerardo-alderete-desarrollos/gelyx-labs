"use client";

import type { BusinessMetrics } from "@/features/dashboard/types/business-metrics";
import { useTranslations } from "next-intl";

const money = (value: number) =>
  value.toLocaleString("es-MX", { style: "currency", currency: "MXN", maximumFractionDigits: 0 });

export function BusinessMetricsCards({ metrics }: { metrics: BusinessMetrics }) {
  const t = useTranslations("pages.dashboard.metrics");
  const cards: { label: string; value: string; hint?: string }[] = [
    { label: t("newLeads"), value: String(metrics.newLeads) },
    { label: t("leadsThisMonth"), value: String(metrics.leadsThisMonth) },
    { label: t("upcomingMeetings"), value: String(metrics.upcomingMeetings) },
    { label: t("activeProjects"), value: String(metrics.activeProjects) },
    { label: t("signedQuotes"), value: String(metrics.signedQuotes), hint: money(metrics.signedQuotesTotal) },
    { label: t("pendingReceipts"), value: String(metrics.pendingReceipts) },
    { label: t("pendingIntakes"), value: String(metrics.pendingIntakes) },
    { label: t("invoicedTotal"), value: money(metrics.invoicedTotal ?? 0) },
    { label: t("collectedTotal"), value: money(metrics.collectedTotal ?? 0) },
    { label: t("pendingTotal"), value: money(metrics.pendingTotal ?? 0) },
    { label: t("overdueTotal"), value: money(metrics.overdueTotal ?? 0) },
  ];

  const funnel = [
    { label: t("funnelLeads"), value: metrics.leadsThisMonth },
    { label: t("funnelSent"), value: metrics.quotesSent ?? 0 },
    { label: t("funnelSigned"), value: metrics.signedQuotes },
    { label: t("funnelReceipts"), value: metrics.receiptsVerified ?? 0 },
    { label: t("funnelProjects"), value: metrics.projectsStarted ?? 0 },
  ];

  return (
    <div className="space-y-4">
      <div className="grid gap-4 sm:grid-cols-2 lg:grid-cols-4">
        {cards.map((card) => (
          <div key={card.label} className="rounded-2xl border border-border bg-card p-5">
            <p className="text-sm text-muted-foreground">{card.label}</p>
            <p className="mt-2 font-heading text-2xl font-bold">{card.value}</p>
            {card.hint && <p className="mt-1 text-xs text-muted-foreground">{card.hint}</p>}
          </div>
        ))}
      </div>
      <div className="rounded-2xl border border-border bg-card p-5">
        <p className="text-sm text-muted-foreground">{t("funnelTitle")}</p>
        <div className="mt-3 flex flex-wrap items-center gap-2 text-sm">
          {funnel.map((step, index) => (
            <span key={step.label} className="flex items-center gap-2">
              {index > 0 && <span className="text-muted-foreground">→</span>}
              <span className="rounded-full bg-muted px-3 py-1">
                {step.label}: <strong>{step.value}</strong>
              </span>
            </span>
          ))}
        </div>
      </div>
    </div>
  );
}
