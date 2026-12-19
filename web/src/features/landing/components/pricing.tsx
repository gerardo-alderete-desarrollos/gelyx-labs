import { useTranslations } from "next-intl";
import { Reveal } from "./reveal";

const plans = [
  { key: "landing", featured: false },
  { key: "corporate", featured: true },
  { key: "store", featured: false },
] as const;

const supportPlans = ["essential", "business", "premium"] as const;

export function Pricing() {
  const t = useTranslations("landing.pricing");
  return (
    <section id="precios" className="py-24">
      <div className="mx-auto max-w-7xl px-6">
        <Reveal>
          <p className="text-sm uppercase tracking-widest text-[var(--brand-cyan)]">{t("eyebrow")}</p>
          <h2 className="mt-3 font-heading text-3xl font-bold tracking-tight md:text-4xl">{t("title")}</h2>
          <p className="mt-3 max-w-2xl text-muted-foreground">{t("subtitle")}</p>
        </Reveal>
        <div className="mt-12 grid gap-6 lg:grid-cols-3">
          {plans.map((plan, index) => {
            const path = `plans.${plan.key}`;
            const features = t.raw(`${path}.features`) as string[];
            return (
              <Reveal key={plan.key} delay={index * 100}>
                <div className={`relative flex h-full flex-col rounded-2xl border p-6 ${plan.featured ? "border-[var(--brand-cyan)] bg-card shadow-xl" : "border-border bg-card"}`}>
                  {plan.featured && <span className="absolute -top-3 left-6 rounded-full bg-[var(--brand-gradient)] px-3 py-1 text-xs font-semibold text-white">{t("popular")}</span>}
                  <h3 className="font-heading text-xl font-semibold">{t(`${path}.name`)}</h3>
                  <p className="mt-2 text-sm text-muted-foreground">{t(`${path}.desc`)}</p>
                  <div className="mt-5">
                    <span className="font-heading text-4xl font-bold">{t(`${path}.price`)}</span>
                    <span className="ml-2 text-sm text-muted-foreground">{t(`${path}.note`)}</span>
                  </div>
                  <ul className="mt-6 flex-1 space-y-2 text-sm text-muted-foreground">
                    {features.map((feature) => <li key={feature} className="flex gap-2"><span className="text-[var(--brand-cyan)]">✓</span><span>{feature}</span></li>)}
                  </ul>
                  <a href="/cotizador" className={`mt-6 inline-flex items-center justify-center rounded-full px-5 py-2.5 text-sm font-medium transition ${plan.featured ? "bg-[var(--brand-gradient)] text-white hover:opacity-90" : "border border-border hover:bg-muted"}`}>
                    {t(`${path}.cta`)}
                  </a>
                </div>
              </Reveal>
            );
          })}
        </div>

        <Reveal delay={80}>
          <div className="mt-8 grid gap-4 md:grid-cols-2">
            <div className="rounded-2xl border border-border bg-card/50 p-6">
              <p className="font-heading text-lg font-semibold">{t("others.landingBusiness.title")}</p>
              <p className="mt-1 text-sm text-muted-foreground">{t("others.landingBusiness.desc")} <span className="font-semibold text-foreground">{t("others.landingBusiness.price")}</span>.</p>
            </div>
            <div className="rounded-2xl border border-border bg-card/50 p-6">
              <p className="font-heading text-lg font-semibold">{t("others.custom.title")}</p>
              <p className="mt-1 text-sm text-muted-foreground">{t("others.custom.desc")} <span className="font-semibold text-foreground">{t("others.custom.price")}</span> {t("others.custom.note")}.</p>
            </div>
          </div>
        </Reveal>

        <Reveal delay={120}>
          <div className="mt-10">
            <h3 className="font-heading text-xl font-semibold">{t("support.title")}</h3>
            <div className="mt-4 grid gap-4 md:grid-cols-3">
              {supportPlans.map((key) => {
                const path = `support.plans.${key}`;
                const items = t.raw(`${path}.items`) as string[];
                return (
                  <div key={key} className="rounded-xl border border-border bg-card p-4">
                    <div className="flex items-baseline justify-between"><span className="font-medium">{t(`${path}.name`)}</span><span className="text-sm font-semibold">{t(`${path}.price`)}</span></div>
                    <ul className="mt-3 space-y-1 text-xs text-muted-foreground">{items.map((item) => <li key={item}>• {item}</li>)}</ul>
                  </div>
                );
              })}
            </div>
            <p className="mt-4 text-xs text-muted-foreground">{t("notes")}</p>
          </div>
        </Reveal>
      </div>
    </section>
  );
}
