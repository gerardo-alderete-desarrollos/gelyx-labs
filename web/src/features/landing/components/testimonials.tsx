import { Reveal } from "./reveal";

const items = [
  { quote: "GELYX Labs entendió el ritmo de un gimnasio: la plataforma de seguimiento quedó rápida para entrenadores y atletas, con métricas claras y lista para crecer con nosotros.", author: "GymerUp", role: "Fundador · Ecosistema fitness" },
  { quote: "El equipo entendió nuestro negocio antes de escribir una línea de código. La gestión de suscripciones y libros infantiles ahora es simple para las familias y escalable para nosotros.", author: "Bookeritos", role: "Dirección de producto · Libros infantiles" },
  { quote: "Profesionales, ágiles y cercanos. Nos construyeron la plataforma con la que operamos reservas y experiencias turísticas todo el año. Los recomiendo para cualquier proyecto digital.", author: "Cambia el Trip", role: "Dirección general · Turismo" },
];

export function Testimonials() {
  return (
    <section className="border-t border-border bg-card/40 py-24">
      <div className="mx-auto max-w-7xl px-6">
        <Reveal>
          <h2 className="font-heading text-3xl font-bold tracking-tight md:text-4xl">Lo que dicen nuestros clientes</h2>
        </Reveal>
        <div className="mt-12 grid gap-6 md:grid-cols-3">
          {items.map((t, i) => (
            <Reveal key={i} delay={i * 120}>
              <figure className="rounded-2xl border border-border bg-card p-6">
                <blockquote className="text-sm text-muted-foreground">“{t.quote}”</blockquote>
                <figcaption className="mt-4 text-sm font-medium">{t.author} <span className="text-muted-foreground">· {t.role}</span></figcaption>
              </figure>
            </Reveal>
          ))}
        </div>
      </div>
    </section>
  );
}