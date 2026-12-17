"use client";

import { useMemo, useState } from "react";
import { Button } from "@/components/ui/button";
import { Input } from "@/components/ui/input";
import { notify } from "@/lib/notify";

export type IntakeItem = { id: string; category: string; label: string; value: string | null; status: string; isRequired: boolean };
export type Intake = { id: string; token: string; status: string; intakeUrl: string; requiredTotal: number; requiredDone: number; submittedAt: string | null; approvedAt: string | null; items: IntakeItem[] };

export const intakeStatuses: Record<string, string> = { pending: "Pendiente", in_progress: "En progreso", submitted: "Enviado", approved: "Aprobado", none: "Sin insumos" };
export const itemStatuses: Record<string, string> = { pending: "Pendiente", received: "Recibido", approved: "Aprobado", not_applicable: "No aplica" };

const categoryLabels: Record<string, string> = {
  identity: "Identidad corporativa", texts: "Textos", images: "Imágenes", products: "Productos y servicios",
  domain: "Dominio", access: "Accesos", references: "Referencias", functionality: "Funcionalidad",
};
const categoryOrder = ["identity", "texts", "images", "products", "domain", "access", "references", "functionality"];

/** Values pointing to a file uploaded through the public files endpoint. */
const isFileUrl = (value: string): boolean => value.startsWith("/api/public/files/");
const isHttpUrl = (value: string): boolean => /^https?:\/\//i.test(value);
const isComplete = (item: IntakeItem): boolean => item.status === "received" || item.status === "approved" || !!item.value?.trim();

function ItemValue({ value }: { value: string }) {
  if (isFileUrl(value)) {
    return (
      <div className="mt-1 flex items-center gap-2">
        {/* The endpoint does not expose the content type: show the thumbnail only when it is an image. */}
        {/* eslint-disable-next-line @next/next/no-img-element */}
        <img src={value} alt="" className="h-12 w-12 rounded border border-border object-cover"
          onError={(e) => { e.currentTarget.style.display = "none"; }} />
        <a href={value} target="_blank" rel="noreferrer" className="text-xs underline">Ver archivo</a>
      </div>
    );
  }
  if (isHttpUrl(value)) {
    return <a href={value} target="_blank" rel="noreferrer" className="mt-1 block break-all text-xs text-sky-700 underline">{value}</a>;
  }
  return <p className="mt-1 whitespace-pre-wrap break-words text-xs text-muted-foreground">{value}</p>;
}

export function IntakePanel({ intake, canManage, onItemStatus, onReview }: {
  intake: Intake;
  /** False for read-only roles (e.g. support without client-projects.update): actions are hidden. */
  canManage: boolean;
  onItemStatus: (itemId: string, status: string) => void;
  onReview: (approve: boolean) => void;
}) {
  const [collapsed, setCollapsed] = useState<Record<string, boolean>>({});

  const grouped = useMemo(() => {
    const map = new Map<string, IntakeItem[]>();
    for (const item of intake.items) map.set(item.category, [...(map.get(item.category) ?? []), item]);
    return [...map.entries()].sort((a, b) => categoryOrder.indexOf(a[0]) - categoryOrder.indexOf(b[0]));
  }, [intake.items]);

  return (
    <div className="rounded-xl border border-border/60 p-4">
      <div className="flex flex-wrap items-center justify-between gap-2">
        <h3 className="font-heading text-sm font-semibold">
          Insumos · {intakeStatuses[intake.status] ?? intake.status} · {intake.requiredDone}/{intake.requiredTotal} obligatorios
        </h3>
        {canManage && (
          <div className="flex flex-wrap gap-2">
            {intake.status === "approved"
              ? <Button size="sm" variant="outline" onClick={() => onReview(false)}>Reabrir insumos</Button>
              : <Button size="sm" onClick={() => onReview(true)}>Aprobar insumos</Button>}
          </div>
        )}
      </div>
      <div className="mt-2 flex flex-wrap items-center gap-2 text-sm">
        <Input readOnly aria-label="Enlace de insumos del cliente" value={intake.intakeUrl} className="min-w-0 flex-1" />
        <Button size="sm" variant="outline" onClick={() => navigator.clipboard.writeText(intake.intakeUrl).then(() => notify.success("Enlace copiado"))}>Copiar enlace</Button>
      </div>

      <div className="mt-4 space-y-4">
        {grouped.map(([category, items]) => {
          const requiredInCategory = items.filter((i) => i.isRequired);
          return (
            <section key={category}>
              <h4 className="font-heading text-sm font-semibold">
                <button type="button" aria-expanded={!collapsed[category]}
                  onClick={() => setCollapsed((prev) => ({ ...prev, [category]: !prev[category] }))}
                  className="flex w-full flex-wrap items-baseline justify-between gap-2 text-left">
                  <span>{categoryLabels[category] ?? category}</span>
                  <span className="flex items-center gap-2 text-xs font-normal text-muted-foreground">
                    {requiredInCategory.length > 0 && `${requiredInCategory.filter(isComplete).length}/${requiredInCategory.length} obligatorios`}
                    <span aria-hidden>{collapsed[category] ? "▸" : "▾"}</span>
                  </span>
                </button>
              </h4>
              {!collapsed[category] && (
                <ul className="mt-2 space-y-2">
                  {items.map((item) => (
                    <li key={item.id} className={`rounded-xl border px-3 py-2 text-sm ${item.status === "approved" ? "border-emerald-300 bg-emerald-50/40" : "border-border/60"}`}>
                      <div className="flex flex-wrap items-center justify-between gap-2">
                        <span className="font-medium">{item.label}{item.isRequired && <span className="ml-1 text-red-600">*</span>}</span>
                        <span className={`rounded-full px-2 py-0.5 text-xs ${item.status === "approved" ? "bg-emerald-100 text-emerald-800" : item.status === "received" ? "bg-amber-100 text-amber-800" : "bg-muted text-muted-foreground"}`}>
                          {itemStatuses[item.status] ?? item.status}
                        </span>
                      </div>
                      {item.value && <ItemValue value={item.value} />}
                      {canManage && (
                        <div className="mt-1 flex flex-wrap gap-3">
                          <button type="button" onClick={() => onItemStatus(item.id, "approved")} className="text-xs text-emerald-700 hover:underline">Aprobar</button>
                          <button type="button" onClick={() => onItemStatus(item.id, "not_applicable")} className="text-xs text-muted-foreground hover:underline">No aplica</button>
                          <button type="button" onClick={() => onItemStatus(item.id, "pending")} className="text-xs text-amber-700 hover:underline">Reabrir</button>
                        </div>
                      )}
                    </li>
                  ))}
                </ul>
              )}
            </section>
          );
        })}
      </div>
    </div>
  );
}
