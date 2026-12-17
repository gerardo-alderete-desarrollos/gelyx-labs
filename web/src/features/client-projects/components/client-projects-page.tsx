"use client";

import { useEffect, useState } from "react";
import { Button } from "@/components/ui/button";
import { Input } from "@/components/ui/input";
import { useSession } from "@/features/auth/hooks/use-session";
import { notify } from "@/lib/notify";
import { FinalQuotePanel } from "./final-quote-panel";
import { IntakePanel, intakeStatuses, type Intake } from "./intake-panel";
import { NpsPanel } from "./nps-panel";
import { ProjectNextStep, ProjectStatusStepper, projectStatusLabels } from "./project-status-stepper";

type Lead = { id: string; name: string; email: string };
type Project = { id: string; name: string; status: string; supportPlanName: string | null; createdAt: string; intake: Intake | null; folio?: string | null };
type Summary = { id: string; name: string; status: string; supportPlanName: string | null; createdAt: string; requiredTotal: number; requiredDone: number; intakeStatus: string; folio?: string | null };
type PortalAccess = { email: string | null; accountExists: boolean; hasPortalRole: boolean };

const projectStatuses = projectStatusLabels;

export function ClientProjectsPage() {
  const { data: session } = useSession();
  const canManage = session?.permissions.includes("client-projects.update") ?? false;
  const [leads, setLeads] = useState<Lead[]>([]);
  const [leadId, setLeadId] = useState("");
  const [projects, setProjects] = useState<Summary[]>([]);
  const [selected, setSelected] = useState<Project | null>(null);
  const [portalAccess, setPortalAccess] = useState<PortalAccess | null>(null);
  const [search, setSearch] = useState("");
  const [statusFilter, setStatusFilter] = useState("");
  const [page, setPage] = useState(0);

  const [total, setTotal] = useState(0);

  async function load(pageNumber = page, searchTerm = search, statusValue = statusFilter) {
    const params = new URLSearchParams({ page: String(pageNumber + 1), pageSize: "10" });
    if (searchTerm.trim()) params.set("search", searchTerm.trim());
    if (statusValue) params.set("status", statusValue);
    const res = await fetch(`/api/client-projects?${params}`);
    if (!res.ok) return;
    const data = (await res.json()) as { items: Summary[]; total: number };
    setProjects(data.items);
    setTotal(data.total);
  }

  useEffect(() => {
    let cancelled = false;
    (async () => {
      const leadsRes = await fetch("/api/leads?page=1&pageSize=100");
      if (cancelled) return;
      if (leadsRes.ok) {
        const items = ((await leadsRes.json()) as { items: Lead[] }).items;
        setLeads(items);
        if (items[0]) setLeadId(items[0].id);
      }
    })();
    return () => { cancelled = true; };
  }, []);

  useEffect(() => {
    let cancelled = false;
    const timer = setTimeout(async () => {
      const params = new URLSearchParams({ page: String(page + 1), pageSize: "10" });
      if (search.trim()) params.set("search", search.trim());
      if (statusFilter) params.set("status", statusFilter);
      const res = await fetch(`/api/client-projects?${params}`);
      if (cancelled || !res.ok) return;
      const data = (await res.json()) as { items: Summary[]; total: number };
      setProjects(data.items);
      setTotal(data.total);
    }, 250);
    return () => { cancelled = true; clearTimeout(timer); };
  }, [page, statusFilter, search]);

  async function open(id: string) {
    const [projectRes, accessRes] = await Promise.all([
      fetch(`/api/client-projects/${id}`),
      fetch(`/api/portal/access/${id}`),
    ]);
    if (projectRes.ok) setSelected((await projectRes.json()) as Project);
    setPortalAccess(accessRes.ok ? ((await accessRes.json()) as PortalAccess) : null);
  }

  async function createProject() {
    if (!leadId) return;
    const res = await fetch("/api/client-projects", {
      method: "POST",
      headers: { "Content-Type": "application/json" },
      body: JSON.stringify({ leadId }),
    });
    if (res.ok) { const created = (await res.json()) as Project; notify.success("Proyecto creado con plantilla de insumos"); await load(); await open(created.id); }
    else notify.error("No se pudo crear el proyecto");
  }

  async function changeStatus(status: string) {
    if (!selected) return;
    const res = await fetch(`/api/client-projects/${selected.id}/status`, {
      method: "PUT",
      headers: { "Content-Type": "application/json" },
      body: JSON.stringify({ status }),
    });
    if (res.ok) { setSelected((await res.json()) as Project); load(); } else notify.error("No se pudo actualizar");
  }

  async function sendNps(projectId: string) {
    const res = await fetch(`/api/client-projects/${projectId}/nps`, { method: "POST" });
    if (res.ok) notify.success("Encuesta NPS enviada");
    else {
      const body = await res.json().catch(() => null) as { code?: string } | null;
      notify.error(body?.code ?? "No se pudo enviar la encuesta");
    }
  }

  async function invitePortalUser(projectId: string) {
    const res = await fetch(`/api/portal/invite/${projectId}`, { method: "POST" });
    if (res.ok) {
      const body = await res.json() as { email: string; userCreated: boolean };
      notify.success(body.userCreated ? `Cuenta del portal creada para ${body.email}` : `Acceso del portal reenviado a ${body.email}`);
      setPortalAccess({ email: body.email, accountExists: true, hasPortalRole: true });
    } else {
      const body = await res.json().catch(() => null) as { code?: string } | null;
      notify.error(body?.code ?? "No se pudo invitar al cliente");
    }
  }

  async function setItemStatus(itemId: string, status: string) {
    const res = await fetch(`/api/client-projects/intake-items/${itemId}`, {
      method: "PUT",
      headers: { "Content-Type": "application/json" },
      body: JSON.stringify({ status }),
    });
    if (res.ok && selected) await open(selected.id);
    else notify.error("No se pudo actualizar el insumo");
  }

  async function review(approve: boolean) {
    if (!selected) return;
    const res = await fetch(`/api/client-projects/${selected.id}/intake/review`, {
      method: "PUT",
      headers: { "Content-Type": "application/json" },
      body: JSON.stringify({ approve }),
    });
    if (res.ok) { setSelected((await res.json()) as Project); load(); notify.success(approve ? "Insumos aprobados" : "Insumos reabiertos"); }
    else notify.error("No se pudo actualizar");
  }

  const pageSize = 10;
  const pageCount = Math.max(1, Math.ceil(total / pageSize));
  const safePage = Math.min(page, pageCount - 1);

  return (
    <div className="space-y-6">
      <div>
        <h1 className="font-heading text-2xl font-bold">Proyectos de clientes</h1>
        <p className="text-sm text-muted-foreground">Crea el proyecto desde un lead, envía la plantilla de insumos y da seguimiento.</p>
      </div>

      <section className="flex flex-wrap items-end gap-3 rounded-2xl border border-border bg-card p-6">
        <label className="min-w-64 flex-1 text-sm">
          <span className="mb-1 block text-muted-foreground">Lead</span>
          <select className="w-full rounded-md border border-input bg-background px-3 py-2 text-sm" value={leadId} onChange={(e) => setLeadId(e.target.value)}>
            {leads.map((l) => <option key={l.id} value={l.id}>{l.name} · {l.email}</option>)}
            {leads.length === 0 && <option value="">Sin leads</option>}
          </select>
        </label>
        <Button onClick={createProject} disabled={!leadId}>Crear proyecto + insumos</Button>
      </section>

      <NpsPanel />

      <div className="flex flex-wrap items-center gap-3">
        <Input className="max-w-xs" placeholder="Buscar proyecto" value={search} onChange={(e) => { setSearch(e.target.value); setPage(0); }} />
        <select className="rounded-md border border-input bg-background px-3 py-2 text-sm" value={statusFilter} onChange={(e) => { setStatusFilter(e.target.value); setPage(0); }}>
          <option value="">Todos los estados</option>
          {Object.entries(projectStatuses).map(([key, label]) => <option key={key} value={key}>{label}</option>)}
        </select>
        <span className="text-sm text-muted-foreground">{total} resultado(s)</span>
      </div>
      <div className="overflow-x-auto rounded-2xl border border-border bg-card">
        <table className="w-full text-sm">
          <thead className="border-b border-border bg-muted/40 text-left">
            <tr><th className="px-4 py-3">Proyecto</th><th className="px-4 py-3">Estado</th><th className="px-4 py-3">Soporte</th><th className="px-4 py-3">Insumos</th><th className="px-4 py-3">Acciones</th></tr>
          </thead>
          <tbody>
            {projects.map((p) => (
              <tr key={p.id} className="border-b border-border/60">
                <td className="px-4 py-3"><div className="font-medium">{p.name}</div><div className="text-xs text-muted-foreground">{p.folio ?? "-"}</div></td>
                <td className="px-4 py-3"><span className="rounded-full bg-muted px-2 py-0.5 text-xs">{projectStatuses[p.status] ?? p.status}</span></td>
                <td className="px-4 py-3">{p.supportPlanName ?? "-"}</td>
                <td className="px-4 py-3">{intakeStatuses[p.intakeStatus] ?? p.intakeStatus} · {p.requiredDone}/{p.requiredTotal}</td>
                <td className="px-4 py-3"><Button size="sm" variant="outline" onClick={() => open(p.id)}>Ver</Button></td>
              </tr>
            ))}
            {projects.length === 0 && <tr><td colSpan={5} className="px-4 py-8 text-center text-muted-foreground">{search || statusFilter ? "Sin resultados con esos filtros." : "Aún no hay proyectos."}</td></tr>}
          </tbody>
        </table>
      </div>
      {pageCount > 1 && (
        <div className="flex items-center justify-end gap-2 text-sm">
          <Button size="sm" variant="outline" disabled={safePage === 0} onClick={() => setPage(safePage - 1)}>Anterior</Button>
          <span className="text-muted-foreground">Página {safePage + 1} de {pageCount}</span>
          <Button size="sm" variant="outline" disabled={safePage >= pageCount - 1} onClick={() => setPage(safePage + 1)}>Siguiente</Button>
        </div>
      )}

      {selected && (
        <div className="space-y-4 rounded-2xl border border-border bg-card p-6">
          <div className="flex flex-wrap items-start justify-between gap-3">
            <div>
              <h2 className="font-heading text-lg font-semibold">{selected.name}</h2>
              <p className="text-sm text-muted-foreground">Creado {new Date(selected.createdAt).toLocaleDateString("es-MX")}{selected.supportPlanName ? ` · soporte ${selected.supportPlanName}` : ""}</p>
            </div>
            <Button variant="ghost" size="sm" onClick={() => setSelected(null)}>Cerrar</Button>
          </div>
          <ProjectStatusStepper status={selected.status} />
          <ProjectNextStep status={selected.status} onAction={(status) => void changeStatus(status)} />
          <div className="flex flex-wrap gap-2">
            <Button size="sm" variant="outline" onClick={() => sendNps(selected.id)}>Enviar encuesta NPS</Button>
            {portalAccess?.hasPortalRole ? (
              <p className="text-sm text-muted-foreground">
                El cliente ya tiene cuenta del portal{portalAccess.email ? ` (${portalAccess.email})` : ""}.
              </p>
            ) : canManage ? (
              <Button size="sm" variant="outline" onClick={() => invitePortalUser(selected.id)}>Crear acceso del cliente</Button>
            ) : null}
          </div>

          <div className="flex flex-wrap items-end gap-3">
            <label className="text-sm">
              <span className="mb-1 block text-muted-foreground">Estado del proyecto</span>
              <select className="rounded-md border border-input bg-background px-3 py-2 text-sm" value={selected.status} onChange={(e) => changeStatus(e.target.value)}>
                {Object.entries(projectStatuses).map(([key, label]) => <option key={key} value={key}>{label}</option>)}
              </select>
            </label>
          </div>

          <FinalQuotePanel projectId={selected.id} />

          {selected.intake && <IntakePanel intake={selected.intake} canManage={canManage} onItemStatus={(itemId, status) => void setItemStatus(itemId, status)} onReview={(approve) => void review(approve)} />}
        </div>
      )}
    </div>
  );
}
