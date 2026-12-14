"use client";

import { useMemo, useState } from "react";
import { Reveal } from "./reveal";

type Pkg = { id: string; name: string; price: number; desc: string; includes: string[] };
type Extra = { id: string; label: string; price: number; originalPrice?: number };

const packages: Pkg[] = [
  { id: "landing", name: "Landing Express", price: 2990, desc: "1 página para presentar tu oferta y recibir contactos.", includes: ["Hasta 5 bloques", "Diseño responsive", "WhatsApp + formulario", "Integración de contenido", "1 ronda de ajustes", "Entrega 3-5 días hábiles"] },
  { id: "web", name: "Web Corporativa", price: 6990, desc: "Sitio de 4 páginas para imagen profesional.", includes: ["Inicio, Nosotros, Servicios, Contacto", "Diseño adaptable", "Formulario + WhatsApp + mapa", "SEO básico por página", "2 rondas de ajustes", "Entrega 7-12 días hábiles"] },
  { id: "ecommerce", name: "Tienda en línea", price: 9990, desc: "Empieza a vender en internet.", includes: ["Hasta 15 productos", "Carrito y checkout", "1 pasarela de pago", "Configuración básica de envíos", "Capacitación inicial", "Diseño adaptable"] },
  { id: "sistema", name: "Software a la medida", price: 29900, desc: "Sistemas, portales y automatización.", includes: ["Levantamiento de requerimientos", "Propuesta funcional/técnica", "Diseño UX/UI", "Desarrollo por fases", "Pruebas y despliegue", "Capacitación y garantía"] },
];

const baseExtras: Extra[] = [
  { id: "bloques", label: "Landing Negocio (hasta 8 bloques)", price: 2000 },
  { id: "blog", label: "Blog / sección de noticias", price: 1500 },
  { id: "seo", label: "SEO inicial + analítica", price: 1200 },
  { id: "copy", label: "Redacción de textos", price: 1500 },
  { id: "wa", label: "Chat WhatsApp Pro / automatización", price: 1200 },
  { id: "catalog", label: "Carga extra de catálogo (+20 prod.)", price: 2000 },
  { id: "dominio-com", label: "Dominio .com (primer año)", price: 230 },
  { id: "dominio-commx", label: "Dominio .com.mx (primer año)", price: 345 },
  { id: "logo", label: "Diseño de logo (opcional)", price: 5000 },
];

const supportPlans = [
  { id: "esencial", name: "Esencial", monthly: 490 },
  { id: "negocio", name: "Negocio", monthly: 890 },
  { id: "premium", name: "Premium", monthly: 1790 },
];

const fmt = (n: number) => n.toLocaleString("es-MX");

export function QuoteCalculator() {
  const [pkgId, setPkgId] = useState("landing");
  const [supportPlanId, setSupportPlanId] = useState("esencial");
  const [selected, setSelected] = useState<string[]>([]);

  const pkg = packages.find((p) => p.id === pkgId)!;
  const supportPlan = supportPlans.find((p) => p.id === supportPlanId)!;
  const planExtras = useMemo((): Extra[] => [
    { id: "plan-mensual", label: `Plan mantenimiento mensual (${supportPlan.name})`, price: supportPlan.monthly },
    { id: "plan-anual", label: `Plan soporte anual (${supportPlan.name})`, price: Math.round(supportPlan.monthly * 12 * 0.9), originalPrice: supportPlan.monthly * 12 },
  ], [supportPlan]);
  const extras = useMemo(() => [...baseExtras, ...planExtras], [planExtras]);
  const total = useMemo(() => pkg.price + extras.filter((e) => selected.includes(e.id)).reduce((s, e) => s + e.price, 0), [pkg, selected, extras]);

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

  function applyToForm() {
    const selectedExtras = extras.filter((e) => selected.includes(e.id));
    const extraNames = selectedExtras.map((e) => e.label);
    const hasSupport = selected.some((x) => x === "plan-mensual" || x === "plan-anual");
    const detail = {
      projectType: pkgId,
      budget: `$${fmt(total)} MXN (estimado)`,
      quote: {
        packageId: pkg.id,
        packageName: pkg.name,
        basePrice: pkg.price,
        extras: selectedExtras.map((e) => ({ id: e.id, label: e.label, price: e.price })),
        scope: pkg.includes,
        supportPlanId: hasSupport ? supportPlan.id : undefined,
        supportPlanName: hasSupport ? supportPlan.name : undefined,
        annualSupport: selected.includes("plan-anual") || undefined,
        subtotal: total,
        currency: "MXN",
        generatedAt: new Date().toISOString(),
      },
      message: `Cotización estimada desde el cotizador:\n- Paquete: ${pkg.name} (desde $${fmt(pkg.price)} MXN + IVA)\n- Extras: ${extraNames.length ? extraNames.join(", ") : "Ninguno"}\n- Total estimado: $${fmt(total)} MXN + IVA\n\nCuéntame más sobre mi proyecto: `,
    };
    window.dispatchEvent(new CustomEvent("gelyx:quote", { detail }));
    document.getElementById("cotizacion")?.scrollIntoView({ behavior: "smooth" });
  }

  const waText = encodeURIComponent(`Hola GELYX Labs, quiero cotizar: ${pkg.name} (${extras.filter(e=>selected.includes(e.id)).map(e=>e.label).join(", ") || "sin extras"}). Estimado: $${fmt(total)} MXN + IVA.`);
  const isCustom = pkgId === "sistema";

  return (
    <section id="cotizador" className="border-t border-border bg-card/40 py-24">
      <div className="mx-auto max-w-7xl px-6">
        <Reveal>
          <p className="text-sm uppercase tracking-widest text-[var(--brand-cyan)]">Cotizador</p>
          <h2 className="mt-3 font-heading text-3xl font-bold tracking-tight md:text-4xl">Calcula tu proyecto en segundos</h2>
          <p className="mt-3 max-w-2xl text-muted-foreground">Elige el tipo de solución y los extras. Obtén un precio estimado al instante (antes de IVA). Sin compromiso.</p>
        </Reveal>

        <div className="mt-10 grid gap-8 lg:grid-cols-[1.2fr_0.8fr]">
          <div className="space-y-6">
            <div>
              <p className="mb-3 text-sm font-medium">1. ¿Qué necesitas?</p>
              <div className="grid gap-3 sm:grid-cols-2">
                {packages.map((p) => (
                  <button key={p.id} type="button" onClick={() => setPkgId(p.id)}
                    className={`rounded-xl border p-4 text-left transition ${pkgId === p.id ? "border-[var(--brand-cyan)] bg-[var(--brand-cyan)]/5 ring-1 ring-[var(--brand-cyan)]" : "border-border bg-card hover:border-foreground/20"}`}>
                    <div className="flex items-center justify-between gap-2">
                      <span className="font-heading font-semibold">{p.name}</span>
                      <span className="text-xs text-muted-foreground">{isCustom && p.id==="sistema" ? "desde " : "desde "}${fmt(p.price)}</span>
                    </div>
                    <p className="mt-1 text-xs text-muted-foreground">{p.desc}</p>
                  </button>
                ))}
              </div>
            </div>

            <div>
              <p className="mb-3 text-sm font-medium">Plan de soporte (opcional)</p>
              <div className="grid gap-3 sm:grid-cols-3">
                {supportPlans.map((p) => (
                  <button key={p.id} type="button" onClick={() => setSupportPlanId(p.id)}
                    className={`rounded-xl border p-4 text-left transition ${supportPlanId === p.id ? "border-[var(--brand-cyan)] bg-[var(--brand-cyan)]/5 ring-1 ring-[var(--brand-cyan)]" : "border-border bg-card hover:border-foreground/20"}`}>
                    <div className="flex items-center justify-between gap-2">
                      <span className="font-heading font-semibold">{p.name}</span>
                      <span className="text-xs text-muted-foreground">{fmt(p.monthly)}/mes</span>
                    </div>
                    <p className="mt-1 text-xs text-muted-foreground">Plan de soporte y mantenimiento</p>
                  </button>
                ))}
              </div>
            </div>

            <div>
              <p className="mb-3 text-sm font-medium">2. Extras (opcional)</p>
              <div className="grid gap-2 sm:grid-cols-2">
                {extras.map((e) => (
                  <label key={e.id} className={`flex cursor-pointer items-center justify-between rounded-lg border px-3 py-2 text-sm transition ${selected.includes(e.id) ? "border-[var(--brand-cyan)] bg-[var(--brand-cyan)]/5" : "border-border hover:bg-muted/40"}`}>
                    <span className="flex items-center gap-2">
                      <input type="checkbox" checked={selected.includes(e.id)} onChange={() => toggle(e.id)} className="h-4 w-4 rounded border-input" />
                      {e.label}
                    </span>
                    <span className="text-xs text-muted-foreground">
                      {e.originalPrice !== undefined ? (
                        <span>
                          <s>+${fmt(e.originalPrice)}</s> → <span className="font-semibold text-foreground">+${fmt(e.price)}</span>
                        </span>
                      ) : (
                        `+${fmt(e.price)}`
                      )}
                    </span>
                  </label>
                ))}
              </div>
            </div>
          </div>

          <div className="rounded-2xl border border-border bg-card p-6 shadow-sm">
            <p className="text-sm text-muted-foreground">Tu estimado</p>
            <p className="mt-1 font-heading text-2xl font-bold">{pkg.name}</p>
            <div className="mt-4 flex items-baseline gap-2">
              <span className="font-heading text-4xl font-bold">${fmt(total)}</span>
              <span className="text-sm text-muted-foreground">MXN + IVA</span>
            </div>
            <p className="mt-1 text-xs text-muted-foreground">{pkgId === "sistema" ? "Precio base de referencia. Se cotiza según diagnóstico y alcance." : "Precio estimado \"desde\". El precio final depende del alcance y se confirma por escrito."}</p>
            <ul className="mt-5 space-y-2 text-sm text-muted-foreground">
              {pkg.includes.map((i) => <li key={i} className="flex gap-2"><span className="text-[var(--brand-cyan)]">✓</span><span>{i}</span></li>)}
              {extras.filter((e) => selected.includes(e.id)).map((e) => <li key={e.id} className="flex gap-2"><span className="text-[var(--brand-cyan)]">+</span><span>{e.label}</span></li>)}
            </ul>
            <div className="mt-6 space-y-3">
              <button type="button" onClick={applyToForm} className="w-full rounded-full bg-[var(--brand-gradient)] px-5 py-3 text-sm font-semibold text-white hover:opacity-90">Solicitar esta cotización</button>
              <a href={`https://wa.me/525562300984?text=${waText}`} target="_blank" rel="noreferrer" className="block w-full rounded-full border border-border px-5 py-3 text-center text-sm font-medium hover:bg-muted">Cotizar por WhatsApp</a>
            </div>
            <p className="mt-4 text-xs text-muted-foreground">* El dominio (.com / .com.mx) se puede agregar como extra opcional. No incluye hosting, correo, licencias de terceros, comisiones de pasarela, pauta ni redacción/fotografía salvo que se agregue. 50% para iniciar el proyecto, 30% tras la primera revisión con el cliente y 20% a la entrega final (con el dominio comprado, si se agregó como extra). Los planes de soporte incluyen garantía de corrección de 90 días por errores atribuibles al desarrollo.</p>
          </div>
        </div>
      </div>
    </section>
  );
}
