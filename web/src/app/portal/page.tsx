import Link from "next/link";
import { cookies } from "next/headers";
import { redirect } from "next/navigation";
import { apiFetch } from "@/lib/api/client";
import { ACCESS_TOKEN_COOKIE } from "@/lib/auth/cookies";
import { PortalPaymentPlan, type PortalMilestone } from "@/features/portal/components/portal-payment-plan";
import { ProjectStatusStepper } from "@/features/client-projects/components/project-status-stepper";

type PortalProject = {
  id: string;
  name: string;
  folio: string | null;
  status: string;
  createdAt: string;
  intakeToken: string | null;
  quoteToken: string | null;
  npsToken: string | null;
  quoteTotal: number | null;
  quoteStatus: string | null;
  npsStatus: string | null;
  milestones: PortalMilestone[];
};

type PortalMe = { name: string; email: string; projects: PortalProject[] };

const projectStatuses: Record<string, string> = {
  quoted: "Cotizado", accepted: "Aceptado", intake: "Insumos", in_development: "En desarrollo",
  first_review: "Primera revisión", delivery: "Entrega", done: "Terminado", support: "Soporte", no_support: "Sin soporte",
};

const money = (value: number) => value.toLocaleString("es-MX", { style: "currency", currency: "MXN" });

async function getPortal(): Promise<PortalMe> {
  const accessToken = (await cookies()).get(ACCESS_TOKEN_COOKIE)?.value;
  if (!accessToken) redirect("/login?returnUrl=/portal");

  const response = await apiFetch("portal/me", accessToken);
  if (response.status === 401) redirect("/login?reason=session-expired&returnUrl=/portal");
  if (response.status === 403) redirect("/403");
  if (!response.ok) throw new Error(`Could not load the client portal (${response.status}).`);
  return await response.json() as PortalMe;
}

export default async function PortalPage() {
  const portal = await getPortal();

  return (
    <div className="space-y-6">
      <header>
        <h1 className="font-heading text-2xl font-bold">Hola, {portal.name}</h1>
        <p className="mt-1 text-sm text-muted-foreground">Aquí puedes seguir tus proyectos, cotizaciones, insumos y encuestas.</p>
      </header>

      {portal.projects.length === 0 && (
        <p className="rounded-2xl border border-border bg-card p-8 text-center text-muted-foreground">
          Aún no hay proyectos asociados a {portal.email}.
        </p>
      )}

      {portal.projects.map((project) => (
        <article key={project.id} className="rounded-2xl border border-border bg-card p-6">
          <div className="flex flex-wrap items-start justify-between gap-3">
            <div>
              <h2 className="font-heading text-lg font-semibold">{project.name}</h2>
              <p className="text-xs text-muted-foreground">
                {project.folio ?? "Sin folio"} · {projectStatuses[project.status] ?? project.status} · {new Date(project.createdAt).toLocaleDateString("es-MX")}
              </p>
            </div>
            {project.quoteTotal !== null && (
              <div className="text-right">
                <p className="text-xs text-muted-foreground">Cotización final</p>
                <p className="font-heading text-xl font-bold">{money(project.quoteTotal)}</p>
              </div>
            )}
          </div>

          <div className="mt-4">
            <ProjectStatusStepper status={project.status} compact />
          </div>

          <div className="mt-4 flex flex-wrap gap-2 text-sm">
            {project.quoteToken && (
              <Link className="rounded-full border border-border px-3 py-1.5 hover:bg-muted" href={`/firma/${project.quoteToken}`}>Ver cotización</Link>
            )}
            {project.intakeToken && (
              <Link className="rounded-full border border-border px-3 py-1.5 hover:bg-muted" href={`/insumos/${project.intakeToken}`}>Insumos del proyecto</Link>
            )}
            {project.npsToken && (
              <Link className="rounded-full border border-border px-3 py-1.5 hover:bg-muted" href={`/nps/${project.npsToken}`}>
                {project.npsStatus === "answered" ? "Encuesta respondida" : "Responder encuesta"}
              </Link>
            )}
            {!project.quoteToken && !project.intakeToken && !project.npsToken && (
              <span className="text-muted-foreground">Sin documentos pendientes.</span>
            )}
          </div>

          <PortalPaymentPlan projectId={project.id} milestones={project.milestones ?? []} canPay={project.quoteStatus === "signed_both" && Boolean(project.quoteToken)} />
        </article>
      ))}
    </div>
  );
}
