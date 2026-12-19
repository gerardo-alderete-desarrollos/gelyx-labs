import { useTranslations } from "next-intl";
import { QuoteForm } from "./quote-form";

export function QuoteSection() {
  const t = useTranslations("landing.quoteSection");
  const benefits = t.raw("benefits") as string[];
  return (
    <section id="cotizacion" className="py-24">
      <div className="mx-auto max-w-7xl px-6">
        <div className="grid gap-12 lg:grid-cols-2">
          <div>
            <p className="text-sm uppercase tracking-widest text-[var(--brand-cyan)]">{t("eyebrow")}</p>
            <h2 className="mt-3 font-heading text-3xl font-bold tracking-tight md:text-4xl">{t("title")}</h2>
            <p className="mt-4 text-muted-foreground">{t("description")}</p>
            <ul className="mt-8 space-y-3 text-sm text-muted-foreground">
              {benefits.map((benefit) => <li key={benefit}>✓ {benefit}</li>)}
            </ul>
            <div className="mt-8 rounded-2xl border border-border bg-card/60 p-5 text-sm">
              <p className="font-medium text-foreground">{t("directTitle")}</p>
              <p className="mt-2 text-muted-foreground">{t("email")} <a className="text-primary hover:underline" href="mailto:gelyxlabs@gmail.com">gelyxlabs@gmail.com</a></p>
              <p className="mt-1 text-muted-foreground">{t("whatsapp")} <a className="text-primary hover:underline" href="https://wa.me/525665076883" target="_blank" rel="noreferrer">+52 56 6507 6883</a></p>
            </div>
          </div>
          <QuoteForm />
        </div>
      </div>
    </section>
  );
}
