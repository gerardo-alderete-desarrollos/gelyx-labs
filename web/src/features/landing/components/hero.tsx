import { buttonVariants } from "@/components/ui/button";
import { Counter } from "./counter";
import { SiteHeader } from "./site-header";
import { Reveal } from "./reveal";
import { AnimatedHeadline } from "./animated-headline";

export function Hero() {
  return (
    <section className="relative overflow-hidden">
      <div className="absolute inset-0 -z-10 bg-[radial-gradient(ellipse_at_top,var(--brand-cyan)/15%,transparent_60%)]" />
      <SiteHeader />

      <div className="mx-auto max-w-7xl px-6 pb-24 pt-16 md:pt-24">
        <p className="mb-4 inline-flex items-center rounded-full border border-border bg-card px-4 py-1.5 text-xs font-medium text-muted-foreground">
          Technology & Innovation · Ideas into reality
        </p>
        <h1 className="font-heading max-w-4xl text-4xl font-bold leading-tight tracking-tight md:text-6xl">
          <AnimatedHeadline text="Convertimos tus ideas en soluciones digitales que hacen crecer tu negocio." />
        </h1>
        <p className="mt-6 max-w-2xl text-lg text-muted-foreground">
          En GELYX Labs diseñamos, desarrollamos e implementamos software a la medida para
          PYMES: consultoría, desarrollo web, datos e inteligencia artificial. Hacemos
          simple lo complejo.
        </p>
        <div className="mt-10 flex flex-wrap gap-4">
          <a href="#cotizacion" className={buttonVariants({ size: "lg" })}>Solicitar cotización</a>
          <a href="#portafolio" className={buttonVariants({ variant: "outline", size: "lg" })}>Ver portafolio</a>
        </div>
        <div className="mt-16 grid grid-cols-2 gap-6 text-sm text-muted-foreground md:grid-cols-4">
          <div><span className="font-heading text-2xl font-bold text-foreground"><Counter to={4} /></span><br />líneas de negocio</div>
          <div><span className="font-heading text-2xl font-bold text-foreground"><Counter to={4} suffix="+" /></span><br />productos propios</div>
          <div><span className="font-heading text-2xl font-bold text-foreground"><Counter to={100} suffix="%" /></span><br />enfoque práctico</div>
          <div><span className="font-heading text-2xl font-bold text-foreground">MX</span><br />con proyección global</div>
        </div>
      </div>
    </section>
  );
}