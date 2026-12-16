"use client";

import { Button } from "@/components/ui/button";

export const projectStatusLabels: Record<string, string> = {
  quoted: "Cotizado",
  accepted: "Aceptado",
  intake: "Insumos",
  in_development: "En desarrollo",
  first_review: "Primera revisión",
  delivery: "Entrega",
  done: "Terminado",
  support: "Soporte",
  no_support: "Sin soporte",
};

const stages = [
  { key: "quoted", label: "Cotizado", hint: "Propuesta y aceptación" },
  { key: "intake", label: "Insumos", hint: "Datos del cliente" },
  { key: "in_development", label: "Desarrollo", hint: "Construcción" },
  { key: "first_review", label: "Revisión", hint: "Primera revisión" },
  { key: "delivery", label: "Entrega", hint: "Entrega final" },
  { key: "done", label: "Terminado", hint: "Proyecto cerrado" },
  { key: "support", label: "Soporte", hint: "Garantía de 90 días" },
  { key: "no_support", label: "Sin soporte", hint: "Garantía vencida" },
];

function normalize(status: string): number {
  const key = status === "accepted" ? "quoted" : status;
  const index = stages.findIndex((stage) => stage.key === key);
  return index < 0 ? 0 : index;
}

export function ProjectStatusStepper({ status, compact = false }: { status: string; compact?: boolean }) {
  const current = normalize(status);
  return (
    <ol className={`flex items-start gap-1 overflow-x-auto rounded-xl border border-border/60 bg-card px-3 py-3 ${compact ? "text-[11px]" : "text-xs"}`}>
      {stages.map((stage, index) => {
        const state = index < current ? "complete" : index === current ? "current" : "upcoming";
        return (
          <li key={stage.key} className="flex min-w-0 flex-1 items-center gap-1.5">
            <span
              className={`flex h-6 w-6 shrink-0 items-center justify-center rounded-full border text-[10px] font-semibold ${
                state === "complete"
                  ? "border-emerald-500 bg-emerald-500 text-white"
                  : state === "current"
                    ? "border-[var(--brand-cyan,#0ea5e9)] bg-[var(--brand-cyan,#0ea5e9)] text-white"
                    : "border-border bg-muted text-muted-foreground"
              }`}
            >
              {state === "complete" ? "✓" : index + 1}
            </span>
            <span className="min-w-0">
              <span className={`block truncate font-medium ${state === "upcoming" ? "text-muted-foreground" : ""}`}>{stage.label}</span>
              {!compact && <span className="block truncate text-muted-foreground">{stage.hint}</span>}
            </span>
            {index < stages.length - 1 && <span className={`h-px min-w-3 flex-1 ${index < current ? "bg-emerald-500" : "bg-border"}`} />}
          </li>
        );
      })}
    </ol>
  );
}

const nextSteps: Record<string, { text: string; action?: string; label?: string }> = {
  quoted: { text: "Falta la cotización final y su firma para empezar." },
  accepted: { text: "Propuesta aceptada: sigue la cotización final." },
  intake: { text: "Recolecta los insumos y el primer pago. Con ambos completos pasa a desarrollo." },
  in_development: { text: "En desarrollo. Cuando tengas la primera versión, envíala a revisión.", action: "first_review", label: "Enviar a revisión" },
  first_review: { text: "En revisión con el cliente. Cuando la apruebe, marca la entrega.", action: "delivery", label: "Marcar entrega" },
  delivery: { text: "Entrega final en curso. Al entregar, marca el proyecto como terminado.", action: "done", label: "Marcar terminado" },
  done: { text: "Proyecto terminado. Inicia la garantía de 90 días con soporte." },
  support: { text: "Soporte activo: garantía de 90 días o plan contratado." },
  no_support: { text: "Garantía vencida y sin plan de soporte contratado." },
};

export function ProjectNextStep({ status, onAction, busy = false }: { status: string; onAction?: (status: string) => void; busy?: boolean }) {
  const step = nextSteps[status] ?? nextSteps.quoted;
  return (
    <div className="flex flex-wrap items-center justify-between gap-3 rounded-xl border border-border/60 bg-muted/30 px-4 py-3 text-sm">
      <p><span className="font-medium">Siguiente paso:</span> {step.text}</p>
      {step.action && onAction && (
        <Button size="sm" disabled={busy} onClick={() => onAction(step.action!)}>{step.label}</Button>
      )}
    </div>
  );
}
