import { useTranslations } from "next-intl";
import { Reveal } from "./reveal";

const services = [
  { key: "consulting", title: "GELYX Consulting" },
  { key: "studio", title: "GELYX Studio" },
  { key: "data", title: "GELYX Data" },
  { key: "ai", title: "GELYX AI" },
];

export function Services() {
  const t = useTranslations("landing.services");
  return (
    <section id="servicios" className="border-t border-border bg-card/40 py-24">
      <div className="mx-auto max-w-7xl px-6">
        <Reveal>
          <h2 className="font-heading text-3xl font-bold tracking-tight md:text-4xl">{t("title")}</h2>
          <p className="mt-3 max-w-2xl text-muted-foreground">{t("subtitle")}</p>
        </Reveal>
        <div className="mt-12 grid gap-6 md:grid-cols-2 lg:grid-cols-4">
          {services.map((service, index) => (
            <Reveal key={service.key} delay={index * 90}>
              <div className="rounded-2xl border border-border bg-card p-6 transition hover:shadow-lg hover:-translate-y-1">
                <h3 className="font-heading text-lg font-semibold">{service.title}</h3>
                <p className="mt-3 text-sm text-muted-foreground">{t(`items.${service.key}`)}</p>
              </div>
            </Reveal>
          ))}
        </div>
      </div>
    </section>
  );
}
