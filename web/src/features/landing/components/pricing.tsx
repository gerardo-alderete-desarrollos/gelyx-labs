import { Reveal } from "./reveal";

const plans = [
  {
    name: "Landing Express",
    price: "$2,990",
    note: "MXN + IVA · pago único",
    desc: "Para emprendedores que necesitan presencia y recibir contactos ya.",
    features: [
      "1 página (hasta 5 bloques/secciones)",
      "Diseño responsive (móvil y escritorio)",
      "Botón WhatsApp + formulario",
      "Integración de tu contenido e imágenes",
      "Publicación y pruebas básicas",
      "1 ronda de ajustes incluida",
      "Entrega: 3 a 5 días hábiles",
    ],
    cta: "Cotizar landing",
    featured: false,
  },
  {
    name: "Web Corporativa",
    price: "$6,990",
    note: "MXN + IVA · pago único",
    desc: "Para empresas que necesitan presentar servicios con imagen profesional.",
    features: [
      "Hasta 4 páginas (Inicio, Nosotros, Servicios, Contacto)",
      "Diseño adaptable a dispositivos móviles",
      "Formulario, WhatsApp y mapa",
      "SEO básico por página",
      "2 rondas de ajustes incluidas",
      "Publicación y configuración",
      "Entrega: 7 a 12 días hábiles",
    ],
    cta: "Cotizar web",
    featured: true,
  },
  {
    name: "Tienda en línea",
    price: "$9,990",
    note: "MXN + IVA · desde",
    desc: "Empieza a vender por internet con catálogo y pagos.",
    features: [
      "Hasta 15 productos iniciales",
      "Carrito y proceso de compra",
      "1 pasarela de pago compatible",
      "Configuración básica de entregas",
      "Diseño adaptable + capacitación inicial",
      "Opción profesional (catálogo ampliado) desde $16,900",
    ],
    cta: "Cotizar tienda",
    featured: false,
  },
];

const support = [
  { name: "Esencial", price: "$490/mes", items: ["Revisión mensual de disponibilidad", "Revisión básica de funcionamiento", "1 hora de cambios menores", "Respaldo mensual", "Monitoreo de disponibilidad", "Actualizaciones de seguridad (plugins, núcleo y tema)", "Garantía de corrección de 90 días", "Respuesta máx. 2 días hábiles"] },
  { name: "Negocio", price: "$890/mes", items: ["Todo lo de Esencial", "Hasta 2 horas de modificaciones", "Actualización de textos e imágenes", "Reporte mensual", "Respuesta máx. 1 día hábiles"] },
  { name: "Premium", price: "$1,790/mes", items: ["Todo lo de Negocio", "Hasta 5 horas de soporte/cambios", "Revisión técnica mensual", "Reporte mensual", "Respuesta máx. 4 horas hábiles"] },
];

export function Pricing() {
  return (
    <section id="precios" className="py-24">
      <div className="mx-auto max-w-7xl px-6">
        <Reveal>
          <p className="text-sm uppercase tracking-widest text-[var(--brand-cyan)]">Precios transparentes</p>
          <h2 className="mt-3 font-heading text-3xl font-bold tracking-tight md:text-4xl">Paquetes para empezar</h2>
          <p className="mt-3 max-w-2xl text-muted-foreground">
            Precios base (antes de IVA) según nuestro catálogo 2026. El precio final se confirma por escrito según alcance.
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
                <a href="/cotizador" className={`mt-6 inline-flex items-center justify-center rounded-full px-5 py-2.5 text-sm font-medium transition ${p.featured ? "bg-[var(--brand-gradient)] text-white hover:opacity-90" : "border border-border hover:bg-muted"}`}>
                  {p.cta}
                </a>
              </div>
            </Reveal>
          ))}
        </div>

        <Reveal delay={80}>
          <div className="mt-8 grid gap-4 md:grid-cols-2">
            <div className="rounded-2xl border border-border bg-card/50 p-6">
              <p className="font-heading text-lg font-semibold">Landing Negocio</p>
              <p className="mt-1 text-sm text-muted-foreground">Landing más completa (hasta 8 bloques, mayor personalización, SEO inicial, 2 rondas de ajustes). <span className="font-semibold text-foreground">$4,990 MXN + IVA</span>.</p>
            </div>
            <div className="rounded-2xl border border-border bg-card/50 p-6">
              <p className="font-heading text-lg font-semibold">Software / sistema a la medida</p>
              <p className="mt-1 text-sm text-muted-foreground">Sistemas, dashboards, portales, APIs y automatización. <span className="font-semibold text-foreground">Desde $29,900 MXN + IVA</span> (sujeto a diagnóstico y alcance).</p>
            </div>
          </div>
        </Reveal>

        <Reveal delay={120}>
          <div className="mt-10">
            <h3 className="font-heading text-xl font-semibold">Soporte y mantenimiento (opcional)</h3>
            <div className="mt-4 grid gap-4 md:grid-cols-3">
              {support.map((s) => (
                <div key={s.name} className="rounded-xl border border-border bg-card p-4">
                  <div className="flex items-baseline justify-between"><span className="font-medium">{s.name}</span><span className="text-sm font-semibold">{s.price}</span></div>
                  <ul className="mt-3 space-y-1 text-xs text-muted-foreground">{s.items.map((it) => <li key={it}>• {it}</li>)}</ul>
                </div>
              ))}
            </div>
            <p className="mt-4 text-xs text-muted-foreground">* Precios antes de IVA. No incluyen hosting, correo empresarial, licencias de terceros, comisiones de pasarela, pauta, redacción/fotografía ni carga masiva, salvo indicación expresa. El dominio (.com / .com.mx) se puede agregar como extra opcional en el cotizador. Los planes de soporte incluyen respaldo mensual, monitoreo de disponibilidad y actualizaciones de seguridad (plugins, núcleo y tema); Negocio y Premium incluyen reporte mensual. La garantía de corrección de 90 días se aplica solo a las correcciones ya realizadas: durante ese periodo el plan Esencial de soporte permanece vigente. 50% para iniciar el proyecto, 30% tras la primera revisión con el cliente y 20% a la entrega final (con el dominio comprado, si se agregó como extra). Garantía de 30 días por errores atribuibles al desarrollo. El precio final se confirma por escrito según alcance.</p>
          </div>
        </Reveal>
      </div>
    </section>
  );
}
