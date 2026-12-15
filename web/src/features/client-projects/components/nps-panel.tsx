"use client";

import { useEffect, useState } from "react";

type NpsSurvey = {
  id: string;
  clientProjectId: string;
  projectName: string;
  email: string;
  name: string | null;
  status: string;
  score: number | null;
  comment: string | null;
  createdAt: string;
  sentAt: string | null;
  answeredAt: string | null;
};

type NpsSummary = {
  total: number;
  answered: number;
  promoters: number;
  passives: number;
  detractors: number;
  score: number;
  surveys: NpsSurvey[];
};

export function NpsPanel() {
  const [summary, setSummary] = useState<NpsSummary | null>(null);

  useEffect(() => {
    fetch("/api/client-projects/nps")
      .then(async (response) => {
        if (response.ok) setSummary(await response.json() as NpsSummary);
      })
      .catch(() => {});
  }, []);

  const answered = summary?.surveys.filter((survey) => survey.status === "answered") ?? [];

  return (
    <section className="space-y-3 rounded-2xl border border-border bg-card p-6">
      <div className="flex flex-wrap items-start justify-between gap-3">
        <div>
          <h2 className="font-heading text-lg font-semibold">NPS</h2>
          <p className="text-sm text-muted-foreground">Encuestas enviadas a clientes al entregar su proyecto.</p>
        </div>
        <div className="text-right">
          <p className="font-heading text-3xl font-bold">{summary?.score ?? 0}</p>
          <p className="text-xs text-muted-foreground">
            {summary?.answered ?? 0} respuesta(s) · {summary?.promoters ?? 0} promotores · {summary?.passives ?? 0} pasivos · {summary?.detractors ?? 0} detractores
          </p>
        </div>
      </div>
      {summary && summary.surveys.length === 0 && <p className="text-sm text-muted-foreground">Aún no hay encuestas. Envía una desde el detalle de un proyecto.</p>}
      {answered.length > 0 && (
        <ul className="space-y-1 text-sm">
          {answered.map((survey) => (
            <li key={survey.id} className="flex items-start justify-between gap-3 rounded-lg border border-border/60 px-3 py-2">
              <span className="min-w-0">
                <span className="font-medium">{survey.name ?? survey.email}</span>
                <span className="text-muted-foreground"> · {survey.projectName}</span>
                {survey.comment && <span className="block truncate text-xs text-muted-foreground">“{survey.comment}”</span>}
              </span>
              <span className={`shrink-0 rounded-full px-2 py-0.5 text-xs font-semibold ${(survey.score ?? 0) >= 9 ? "bg-emerald-100 text-emerald-800" : (survey.score ?? 0) >= 7 ? "bg-amber-100 text-amber-800" : "bg-red-100 text-red-800"}`}>
                {survey.score}/10
              </span>
            </li>
          ))}
        </ul>
      )}
    </section>
  );
}
