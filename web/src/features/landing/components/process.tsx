import { useTranslations } from "next-intl";
import { Reveal } from "./reveal";

const steps = [
  { n: "01", key: "understand" },
  { n: "02", key: "design" },
  { n: "03", key: "build" },
  { n: "04", key: "support" },
];

export function Process() {
  const t = useTranslations("landing.process");
  return (
    <section id="proceso" className="border-t border-border bg-card/40 py-24">
      <div className="mx-auto max-w-7xl px-6">
        <Reveal>
          <h2 className="font-heading text-3xl font-bold tracking-tight md:text-4xl">{t("title")}</h2>
        </Reveal>
        <div className="mt-12 grid gap-6 md:grid-cols-4">
          {steps.map((step, index) => (
            <Reveal key={step.n} delay={index * 100}>
              <div className="rounded-2xl border border-border bg-card p-6 transition hover:-translate-y-1">
                <span className="font-heading text-3xl font-bold text-[var(--brand-cyan)]">{step.n}</span>
                <h3 className="mt-3 font-heading text-lg font-semibold">{t(`steps.${step.key}.title`)}</h3>
                <p className="mt-2 text-sm text-muted-foreground">{t(`steps.${step.key}.desc`)}</p>
              </div>
            </Reveal>
          ))}
        </div>
      </div>
    </section>
  );
}
