import { useTranslations } from "next-intl";
import { Reveal } from "./reveal";

const items = [
  { key: "gymerup", author: "GymerUp" },
  { key: "bookeritos", author: "Bookeritos" },
  { key: "trip", author: "Cambia el Trip" },
];

export function Testimonials() {
  const t = useTranslations("landing.testimonials");
  return (
    <section className="border-t border-border bg-card/40 py-24">
      <div className="mx-auto max-w-7xl px-6">
        <Reveal>
          <h2 className="font-heading text-3xl font-bold tracking-tight md:text-4xl">{t("title")}</h2>
        </Reveal>
        <div className="mt-12 grid gap-6 md:grid-cols-3">
          {items.map((item, index) => (
            <Reveal key={item.key} delay={index * 120}>
              <figure className="rounded-2xl border border-border bg-card p-6">
                <blockquote className="text-sm text-muted-foreground">“{t(`items.${item.key}.quote`)}”</blockquote>
                <figcaption className="mt-4 text-sm font-medium">{item.author} <span className="text-muted-foreground">· {t(`items.${item.key}.role`)}</span></figcaption>
              </figure>
            </Reveal>
          ))}
        </div>
      </div>
    </section>
  );
}
