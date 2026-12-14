import { Reveal } from "./reveal";

const plans = [
  {
    name: "Landing Page",
    price: "$3,990",
    note: "MXN + IVA · pago único",
    desc: "Ideal para captar clientes y validar tu oferta.",
    features: [
      "1 página de alto impacto (hasta 6 secciones)",
      "Diseño responsive (móvil y escritorio)",
      "Botón WhatsApp + formulario de contacto",
      "SEO básico y carga rápida",
      "Dominio .com.mx + hosting + SSL 1er año",
      "Entrega estimada: 5 a 7 días hábiles",
      "1 ronda de ajustes incluida",
    ],
    cta: "Cotizar landing",
    featured: false,
  },
  {
    name: "Web Profesional",
    price: "$8,900",
    note: "MXN + IVA · pago único",
    desc: "Para negocios que necesitan presencia sólida y confianza.",
    features: [
      "Hasta 5 secciones/páginas",
      "Diseño a medida con tu marca",
      "Formularios, mapas y redes sociales",
      "SEO básico + Google Analytics",
      "Dominio .com.mx + hosting + SSL 1er año",
      "Entrega estimada: 10 a 15 días hábiles",
      "2 rondas de ajustes incluidas",
    ],
    cta: "Cotizar web",
    featured: true,
  },
  {
    name: "Tienda en línea",
    price: "$14,900",
    note: "MXN + IVA · desde",
    desc: "Vende tus productos con pagos y catálogo administrable.",
    features: [
      "Catálogo (hasta 30 productos iniciales)",
      "Carrito y pasarela de pago",
      "Panel para administrar productos",
      "WhatsApp + correo de notificaciones",
      "Dominio .com.mx + hosting + SSL 1er año",
      "Capacitación y entrega guiada",
    ],
    cta: "Cotizar tienda",
    featured: false,
  },
];

export function Pricing() {
  return (
    <section id="precios" className="py-24">
      <div className="mx-auto max-w-7xl px-6">
        <Reveal>
          <p className="text-sm uppercase tracking-widest text-[var(--brand-cyan)]">Precios transparentes</p>
          <h2 className="mt-3 font-heading text-3xl font-bold tracking-tight md:text-4xl">Paquetes para empezar</h2>
          <p className="mt-3 max-w-2xl text-muted-foreground">
            Precios claros para PYMEs. Si tu proyecto requiere algo especial, te cotizamos a la medida.
          </p>
        </Reveal>
        <div className="mt-12 grid gap-6 lg:grid-cols-3">
          {plans.map((p, i) => (
            <Reveal key={p.name} delay={i * 100}>
              <div className={`relative flex h-full flex-col rounded-2xl border p-6 ${p.featured ? "border-[var(--brand-cyan)] bg-card shadow-xl" : "border-border bg-card"}`}>
                {p.featured && <span className="absolute -top-3 left-6 rounded-full bg-[var(--brand-gradient)] px-3 py-1 text-xs font-semibold text-white">Más popular</span>}
                <h3 className="font-heading text-xl font-semibold">{p.name}</h3>
                <p className="mt-2 text-sm text-muted-foreground">{p.desc}</p>
                <div className="mt-5">
                  <span className="font-heading text-4xl font-bold">{p.price}</span>
                  <span className="ml-2 text-sm text-muted-foreground">{p.note}</span>
                </div>
                <ul className="mt-6 flex-1 space-y-2 text-sm text-muted-foreground">
                  {p.features.map((f) => <li key={f} className="flex gap-2"><span className="text-[var(--brand-cyan)]">✓</span><span>{f}</span></li>)}
                </ul>
                <a href="#cotizacion" className={`mt-6 inline-flex items-center justify-center rounded-full px-5 py-2.5 text-sm font-medium transition ${p.featured ? "bg-[var(--brand-gradient)] text-white hover:opacity-90" : "border border-border hover:bg-muted"}`}>
                  {p.cta}
                </a>
              </div>
            </Reveal>
          ))}
        </div>
        <Reveal delay={120}>
          <div className="mt-8 rounded-2xl border border-border bg-card/50 p-6 text-sm text-muted-foreground">
            <p><span className="font-medium text-foreground">¿Necesitas algo a la medida?</span> Sistemas, apps, automatizaciones, IA o integraciones. Cotizamos según alcance tras una reunión de diagnóstico.</p>
            <p className="mt-2">* Dominio .com tiene costo adicional (aprox. $350–$450 MXN/año). Hosting/dominio renovación anual desde $1,200 MXN. Precios sujetos a alcance final.</p>
          </div>
        </Reveal>
      </div>
    </section>
  );
}
