"use client";

import { useMemo, useState } from "react";
import { useTranslations } from "next-intl";
import type { PublicCatalog } from "@/features/catalog/types/catalog.types";
import { Reveal } from "./reveal";

type Pkg = { id: string; name: string; price: number; desc: string; includes: string[] };
type Extra = { id: string; label: string; price: number; originalPrice?: number };

/**
 * Used only when the public catalog cannot be loaded from the API, so the
 * landing keeps working during an API outage. Prices and names are always
 * recomputed server-side from the database catalog when a lead is created.
 */
const fallbackCatalog: PublicCatalog = {
  packages: [
    { id: "landing", name: "Landing Express", price: 2990 },
    { id: "web", name: "Web Corporativa", price: 6990 },
    { id: "ecommerce", name: "Tienda en línea", price: 9990 },
    { id: "sistema", name: "Software a la medida", price: 29900 },
  ],
  extras: [
    { id: "bloques", name: "Landing Negocio (hasta 8 bloques)", price: 2000 },
    { id: "blog", name: "Blog / sección de noticias", price: 1500 },
    { id: "seo", name: "SEO inicial + analítica", price: 1200 },
    { id: "copy", name: "Redacción de textos", price: 1500 },
    { id: "wa", name: "Chat WhatsApp Pro / automatización", price: 1200 },
    { id: "catalog", name: "Carga extra de catálogo (+20 prod.)", price: 2000 },
    { id: "dominio-com", name: "Dominio .com (primer año)", price: 230 },
    { id: "dominio-commx", name: "Dominio .com.mx (primer año)", price: 345 },
    { id: "logo", name: "Diseño de logo (opcional)", price: 5000 },
    { id: "ai-agents", name: "Integración de agentes de IA", price: 4900 },
  ],
  supportPlans: [
    { id: "esencial", name: "Esencial", price: 490 },
    { id: "negocio", name: "Negocio", price: 890 },
    { id: "premium", name: "Premium", price: 1790 },
  ],
};

const fmt = (n: number) => n.toLocaleString("es-MX");

export function QuoteCalculator({ catalog }: Readonly<{ catalog?: PublicCatalog | null }>) {
  const t = useTranslations("landing.calculator");
  const source = catalog ?? fallbackCatalog;

  const packages = useMemo((): Pkg[] => source.packages.map((entry) => {
    const known = ["landing", "web", "ecommerce", "sistema"].includes(entry.id);
    return {
      id: entry.id,
      name: entry.name,
      price: entry.price,
      desc: known ? t(`packages.${entry.id}.desc`) : "",
      includes: known ? (t.raw(`packages.${entry.id}.includes`) as string[]) : [],
    };
  }), [source, t]);

  const supportPlans = source.supportPlans;
  // Catalog entries are data in Spanish: translate known keys, fall back to the catalog name.
  const extraLabel = (id: string, fallback: string) => t.has(`extras.${id}`) ? t(`extras.${id}`) : fallback;
  const supportName = (id: string, fallback: string) => t.has(`supportPlans.${id}`) ? t(`supportPlans.${id}`) : fallback;
  const [pkgId, setPkgId] = useState(packages[0]?.id ?? "");
  // The support plan is optional: empty means the client does not want support.
  const [supportPlanId, setSupportPlanId] = useState("");
  const [selected, setSelected] = useState<string[]>([]);

  const pkg = packages.find((entry) => entry.id === pkgId) ?? packages[0];
  const supportPlan = supportPlans.find((entry) => entry.id === supportPlanId);

  const planExtras = useMemo((): Extra[] => supportPlan ? [
    { id: "plan-mensual", label: t("monthlyPlan", { name: supportName(supportPlan.id, supportPlan.name) }), price: supportPlan.price },
    { id: "plan-anual", label: t("annualPlan", { name: supportName(supportPlan.id, supportPlan.name) }), price: Math.round(supportPlan.price * 12 * 0.9), originalPrice: supportPlan.price * 12 },
  ] : [], [supportPlan, t]);

  const extras = useMemo((): Extra[] => [
    ...source.extras.map((entry) => ({ id: entry.id, label: extraLabel(entry.id, entry.name), price: entry.price })),
    ...planExtras,
  ], [source, planExtras]);

  const selectedExtras = extras.filter((extra) => selected.includes(extra.id));
  const total = pkg ? pkg.price + selectedExtras.reduce((sum, extra) => sum + extra.price, 0) : 0;

  function toggle(id: string) {
    setSelected((prev) => {
      let next = prev.includes(id) ? prev.filter((x) => x !== id) : [...prev, id];
      // Dominio .com y .com.mx son excluyentes
      if (id === "dominio-com" || id === "dominio-commx") {
        next = next.filter((x) => x !== (id === "dominio-com" ? "dominio-commx" : "dominio-com"));
      }
      // El plan mensual y el plan anual de soporte son excluyentes
      if (id === "plan-mensual" || id === "plan-anual") {
        next = next.filter((x) => x !== (id === "plan-mensual" ? "plan-anual" : "plan-mensual"));
      }
      return next;
    });
  }

  if (!pkg) {
    return (
      <section id="cotizador" className="border-t border-border bg-card/40 py-24">
        <div className="mx-auto max-w-7xl px-6 text-center text-muted-foreground">
          {t("unavailable")}
        </div>
      </section>
    );
  }

  function applyToForm() {
    const extraNames = selectedExtras.map((extra) => extra.label);
    const hasSupport = selectedExtras.some((extra) => extra.id === "plan-mensual" || extra.id === "plan-anual");
    const detail = {
      projectType: pkgId,
      budget: `$${fmt(total)} MXN (estimado)`,
      quote: {
        packageId: pkg.id,
        packageName: pkg.name,
        basePrice: pkg.price,
        extras: selectedExtras.map((extra) => ({ id: extra.id, label: extra.label, price: extra.price })),
        scope: pkg.includes,
        supportPlanId: hasSupport ? supportPlan?.id : undefined,
        supportPlanName: hasSupport && supportPlan ? supportName(supportPlan.id, supportPlan.name) : undefined,
        annualSupport: selected.includes("plan-anual") || undefined,
        subtotal: total,
        currency: "MXN",
        generatedAt: new Date().toISOString(),
      },
      message: t("leadMessage", {
        package: pkg.name,
        price: fmt(pkg.price),
        extras: extraNames.length ? extraNames.join(", ") : t("noExtras"),
        total: fmt(total),
      }),
    };
    window.dispatchEvent(new CustomEvent("gelyx:quote", { detail }));
    document.getElementById("cotizacion")?.scrollIntoView({ behavior: "smooth" });
  }

  const waText = encodeURIComponent(t("whatsappMessage", {
    package: pkg.name,
    extras: selectedExtras.map((extra) => extra.label).join(", ") || t("noExtras"),
    total: fmt(total),
  }));
  const isCustom = pkgId === "sistema";

  return (
    <section id="cotizador" className="border-t border-border bg-card/40 py-24">
      <div className="mx-auto max-w-7xl px-6">
        <Reveal>
          <p className="text-sm uppercase tracking-widest text-[var(--brand-cyan)]">{t("eyebrow")}</p>
          <h2 className="mt-3 font-heading text-3xl font-bold tracking-tight md:text-4xl">{t("title")}</h2>
          <p className="mt-3 max-w-2xl text-muted-foreground">{t("subtitle")}</p>
        </Reveal>

        <div className="mt-10 grid gap-8 lg:grid-cols-[1.2fr_0.8fr]">
          <div className="space-y-6">
            <div>
              <p className="mb-3 text-sm font-medium">{t("step1")}</p>
              <div className="grid gap-3 sm:grid-cols-2">
                {packages.map((entry) => (
                  <button key={entry.id} type="button" onClick={() => setPkgId(entry.id)}
                    className={`rounded-xl border p-4 text-left transition ${pkgId === entry.id ? "border-[var(--brand-cyan)] bg-[var(--brand-cyan)]/5 ring-1 ring-[var(--brand-cyan)]" : "border-border bg-card hover:border-foreground/20"}`}>
                    <div className="flex items-center justify-between gap-2">
                      <span className="font-heading font-semibold">{entry.name}</span>
                      <span className="text-xs text-muted-foreground">{t("from")} ${fmt(entry.price)}</span>
                    </div>
                    {entry.desc && <p className="mt-1 text-xs text-muted-foreground">{entry.desc}</p>}
                  </button>
                ))}
              </div>
            </div>

            {supportPlans.length > 0 && (
              <div>
                <p className="mb-3 text-sm font-medium">{t("supportOptional")}</p>
                <div className="grid gap-3 sm:grid-cols-3">
                  <button type="button" onClick={() => setSupportPlanId("")}
                    className={`rounded-xl border p-4 text-left transition ${supportPlanId === "" ? "border-[var(--brand-cyan)] bg-[var(--brand-cyan)]/5 ring-1 ring-[var(--brand-cyan)]" : "border-border bg-card hover:border-foreground/20"}`}>
                    <div className="flex items-center justify-between gap-2">
                      <span className="font-heading font-semibold">{t("noSupport")}</span>
                      <span className="text-xs text-muted-foreground">$0</span>
                    </div>
                    <p className="mt-1 text-xs text-muted-foreground">{t("noSupportDesc")}</p>
                  </button>
                  {supportPlans.map((plan) => (
                    <button key={plan.id} type="button" onClick={() => setSupportPlanId(plan.id)}
                      className={`rounded-xl border p-4 text-left transition ${supportPlanId === plan.id ? "border-[var(--brand-cyan)] bg-[var(--brand-cyan)]/5 ring-1 ring-[var(--brand-cyan)]" : "border-border bg-card hover:border-foreground/20"}`}>
                      <div className="flex items-center justify-between gap-2">
                        <span className="font-heading font-semibold">{supportName(plan.id, plan.name)}</span>
                        <span className="text-xs text-muted-foreground">{fmt(plan.price)}{t("perMonth")}</span>
                      </div>
                      <p className="mt-1 text-xs text-muted-foreground">{t("supportDesc")}</p>
                    </button>
                  ))}
                </div>
              </div>
            )}

            <div>
              <p className="mb-3 text-sm font-medium">{t("step2")}</p>
              <div className="grid gap-2 sm:grid-cols-2">
                {extras.map((extra) => (
                  <label key={extra.id} className={`flex cursor-pointer items-center justify-between rounded-lg border px-3 py-2 text-sm transition ${selected.includes(extra.id) ? "border-[var(--brand-cyan)] bg-[var(--brand-cyan)]/5" : "border-border hover:bg-muted/40"}`}>
                    <span className="flex items-center gap-2">
                      <input type="checkbox" checked={selected.includes(extra.id)} onChange={() => toggle(extra.id)} className="h-4 w-4 rounded border-input" />
                      {extra.label}
                    </span>
                    <span className="text-xs text-muted-foreground">
                      {extra.originalPrice !== undefined ? (
                        <span>
                          <s>+${fmt(extra.originalPrice)}</s> → <span className="font-semibold text-foreground">+${fmt(extra.price)}</span>
                        </span>
                      ) : (
                        `+${fmt(extra.price)}`
                      )}
                    </span>
                  </label>
                ))}
              </div>
            </div>
          </div>

          <div className="rounded-2xl border border-border bg-card p-6 shadow-sm">
            <p className="text-sm text-muted-foreground">{t("estimate")}</p>
            <p className="mt-1 font-heading text-2xl font-bold">{pkg.name}</p>
            <div className="mt-4 flex items-baseline gap-2">
              <span className="font-heading text-4xl font-bold">${fmt(total)}</span>
              <span className="text-sm text-muted-foreground">{t("vat")}</span>
            </div>
            <p className="mt-1 text-xs text-muted-foreground">{isCustom ? t("customPriceNote") : t("estimateNote")}</p>
            <ul className="mt-5 space-y-2 text-sm text-muted-foreground">
              {pkg.includes.map((item) => <li key={item} className="flex gap-2"><span className="text-[var(--brand-cyan)]">✓</span><span>{item}</span></li>)}
              {selectedExtras.map((extra) => <li key={extra.id} className="flex gap-2"><span className="text-[var(--brand-cyan)]">+</span><span>{extra.label}</span></li>)}
            </ul>
            <div className="mt-6 space-y-3">
              <button type="button" onClick={applyToForm} className="w-full rounded-full bg-[var(--brand-gradient)] px-5 py-3 text-sm font-semibold text-white hover:opacity-90">{t("requestQuote")}</button>
              <a href={`https://wa.me/525665076883?text=${waText}`} target="_blank" rel="noreferrer" className="block w-full rounded-full border border-border px-5 py-3 text-center text-sm font-medium hover:bg-muted">{t("whatsappQuote")}</a>
            </div>
            <p className="mt-4 text-xs text-muted-foreground">* {t("domainNote")} {t("paymentNote")} {t("warrantyNote")}</p>
          </div>
        </div>
      </div>
    </section>
  );
}
