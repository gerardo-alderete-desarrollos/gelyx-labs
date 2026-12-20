import { useTranslations } from "next-intl";
import { Reveal } from "./reveal";

type Project = {
  id: string;
  name: string;
  shortDescription?: string | null;
  url?: string | null;
  imageUrl?: string | null;
  category?: string | null;
  isFeatured: boolean;
};

const fallback = [
  { id: "gymerup", name: "GymerUp", shortDescription: "Seguimiento de entrenamiento y ecosistema fitness.", url: "https://gymerup-web.vercel.app/", imageUrl: "/portfolio/gymerup.webp", category: "Fitness", isFeatured: true },
  { id: "bookeritos", name: "Bookeritos", shortDescription: "Suscripción y gestión de libros infantiles.", url: "https://bookeritos-web-v2.vercel.app/", imageUrl: "/portfolio/bookeritos.webp", category: "Educación", isFeatured: true },
  { id: "cambiaeltrip", name: "Cambia el Trip", shortDescription: "Experiencias turísticas habilitadas por tecnología propia.", url: "https://cambiandoeltrip-web.vercel.app/", imageUrl: "/portfolio/trip.webp", category: "Turismo", isFeatured: true },
  { id: "contasync", name: "ContaSync", shortDescription: "Automatización contable y conciliación.", url: "https://contasync-web.vercel.app/", imageUrl: "/portfolio/contasync.webp", category: "Fintech", isFeatured: true },
];

export function Portfolio({ projects }: { projects: Project[] }) {
  const t = useTranslations("landing.portfolio");
  const items = projects.length ? projects : fallback;
  return (
    <section id="portafolio" className="py-24">
      <div className="mx-auto max-w-7xl px-6">
        <h2 className="font-heading text-3xl font-bold tracking-tight md:text-4xl">{t("title")}</h2>
        <p className="mt-3 max-w-2xl text-muted-foreground">{t("subtitle")}</p>
        <div className="mt-12 grid gap-6 md:grid-cols-2 lg:grid-cols-4">
          {items.map((project, index) => {
            const known = t.has(`items.${project.id}.description`);
            const description = known ? t(`items.${project.id}.description`) : project.shortDescription;
            const category = t.has(`items.${project.id}.category`) ? t(`items.${project.id}.category`) : project.category ?? t("product");
            return (
            <Reveal key={project.id} delay={index * 80}>
              <article className="group overflow-hidden rounded-2xl border border-border bg-card transition-all duration-300 hover:-translate-y-2 hover:shadow-2xl">
                <div className="relative h-52 overflow-hidden bg-black">
                  {project.imageUrl ? (
                    <img src={project.imageUrl} alt={project.name} className="h-full w-full object-contain transition-transform duration-700 group-hover:scale-105" />
                  ) : (
                    <div className="flex h-full items-center justify-center bg-[var(--brand-gradient)]">
                      <span className="font-heading text-2xl font-bold text-white">{project.name}</span>
                    </div>
                  )}
                </div>
                <div className="p-5">
                  <span className="text-xs font-medium uppercase tracking-wide text-muted-foreground">{category}</span>
                  <h3 className="mt-1 font-heading text-xl font-bold">{project.name}</h3>
                  <p className="mt-1 text-sm text-muted-foreground">{description}</p>
                  {project.url ? (
                    <a href={project.url} target="_blank" rel="noreferrer" className="mt-3 inline-flex w-fit items-center gap-1 rounded-full bg-[var(--brand-gradient)] px-4 py-1.5 text-sm font-medium text-white transition hover:opacity-90">
                      {t("visit")}
                    </a>
                  ) : null}
                </div>
              </article>
            </Reveal>
            );
          })}
        </div>
      </div>
    </section>
  );
}
