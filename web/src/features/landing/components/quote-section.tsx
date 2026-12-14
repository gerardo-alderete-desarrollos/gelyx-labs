import { QuoteForm } from "./quote-form";

export function QuoteSection() {
  return (
    <section id="cotizacion" className="py-24">
      <div className="mx-auto max-w-7xl px-6">
        <div className="grid gap-12 lg:grid-cols-2">
          <div>
            <p className="text-sm uppercase tracking-widest text-[var(--brand-cyan)]">Primer paso</p>
            <h2 className="mt-3 font-heading text-3xl font-bold tracking-tight md:text-4xl">Solicita una cotización</h2>
            <p className="mt-4 text-muted-foreground">
              Cuéntanos tu proyecto y te respondemos con una propuesta clara. Sin compromiso y sin letra chica.
            </p>
            <ul className="mt-8 space-y-3 text-sm text-muted-foreground">
              <li>✓ Respuesta en menos de 24 horas hábiles</li>
              <li>✓ Diagnóstico inicial sin costo</li>
              <li>✓ Propuesta con alcance, tiempo y precio</li>
              <li>✓ Opción de reunión para revisar tu proyecto</li>
            </ul>
            <div className="mt-8 rounded-2xl border border-border bg-card/60 p-5 text-sm">
              <p className="font-medium text-foreground">¿Prefieres escribirnos directo?</p>
              <p className="mt-2 text-muted-foreground">Correo: <a className="text-primary hover:underline" href="mailto:gelyxlabs@gmail.com">gelyxlabs@gmail.com</a></p>
              <p className="mt-1 text-muted-foreground">WhatsApp: <a className="text-primary hover:underline" href="https://wa.me/5210000000000" target="_blank" rel="noreferrer">+52 1 000 000 0000</a> (actualiza este número)</p>
            </div>
          </div>
          <QuoteForm />
        </div>
      </div>
    </section>
  );
}
