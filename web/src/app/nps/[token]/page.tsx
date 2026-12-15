"use client";

import { useEffect, useState } from "react";
import { useParams } from "next/navigation";
import { Button } from "@/components/ui/button";

type PublicNps = {
  projectName: string;
  name: string | null;
  status: string;
  score: number | null;
  comment: string | null;
};

const scores = [0, 1, 2, 3, 4, 5, 6, 7, 8, 9, 10];

export default function NpsPage() {
  const { token } = useParams<{ token: string }>();
  const [survey, setSurvey] = useState<PublicNps | null>(null);
  const [score, setScore] = useState<number | null>(null);
  const [comment, setComment] = useState("");
  const [error, setError] = useState<string | null>(null);
  const [loading, setLoading] = useState(true);
  const [sending, setSending] = useState(false);

  useEffect(() => {
    fetch(`/api/public/nps/${encodeURIComponent(token)}`)
      .then(async (response) => {
        if (!response.ok) throw new Error("not_found");
        setSurvey(await response.json() as PublicNps);
      })
      .catch(() => setError("No encontramos esta encuesta. Revisa el enlace del correo."))
      .finally(() => setLoading(false));
  }, [token]);

  async function submit() {
    if (score === null) return;
    setSending(true);
    setError(null);
    try {
      const response = await fetch(`/api/public/nps/${encodeURIComponent(token)}`, {
        method: "POST",
        headers: { "Content-Type": "application/json" },
        body: JSON.stringify({ score, comment }),
      });
      const body = await response.json().catch(() => null) as (PublicNps & { code?: string }) | null;
      if (!response.ok) throw new Error(body?.code ?? "request_failed");
      setSurvey(body);
    } catch (caught) {
      const code = caught instanceof Error ? caught.message : "request_failed";
      setError(code === "nps_already_answered"
        ? "Esta encuesta ya fue respondida. ¡Gracias!"
        : "No se pudo enviar la respuesta. Intenta de nuevo.");
    } finally {
      setSending(false);
    }
  }

  return (
    <main className="min-h-screen bg-background px-6 py-16 text-foreground">
      <div className="mx-auto max-w-xl">
        <img src="/brand/logo.png" alt="GELYX Labs" className="h-10" />
        <div className="mt-8 rounded-2xl border border-border bg-card p-8">
          {loading && <p className="text-muted-foreground">Cargando encuesta…</p>}
          {!loading && error && !survey && <p className="text-destructive">{error}</p>}
          {survey && survey.status === "answered" && (
            <div className="space-y-3">
              <h1 className="font-heading text-2xl font-bold">¡Gracias por tu respuesta!</h1>
              <p className="text-muted-foreground">Tu calificación: <span className="font-semibold text-foreground">{survey.score}/10</span></p>
              {survey.comment && <p className="text-sm text-muted-foreground">“{survey.comment}”</p>}
            </div>
          )}
          {survey && survey.status !== "answered" && (
            <div className="space-y-6">
              <div>
                <h1 className="font-heading text-2xl font-bold">¿Cómo fue tu experiencia?</h1>
                <p className="mt-2 text-muted-foreground">
                  {survey.name ? `Hola ${survey.name}: ` : ""}¿Qué tan probable es que recomiendes GELYX Labs a un colega o amigo?
                </p>
                <p className="mt-1 text-xs text-muted-foreground">Proyecto: {survey.projectName}</p>
              </div>
              <div>
                <div className="flex flex-wrap gap-2">
                  {scores.map((value) => (
                    <button
                      key={value}
                      type="button"
                      aria-pressed={score === value}
                      onClick={() => setScore(value)}
                      className={`size-10 rounded-lg border text-sm font-medium transition ${score === value ? "border-primary bg-primary text-primary-foreground" : "border-border hover:bg-muted"}`}
                    >
                      {value}
                    </button>
                  ))}
                </div>
                <div className="mt-1 flex justify-between text-xs text-muted-foreground"><span>Nada probable</span><span>Muy probable</span></div>
              </div>
              <label className="block space-y-2">
                <span className="text-sm font-medium">¿Qué podríamos mejorar? (opcional)</span>
                <textarea
                  rows={4}
                  maxLength={2000}
                  value={comment}
                  onChange={(event) => setComment(event.target.value)}
                  className="flex w-full rounded-md border border-input bg-background px-3 py-2 text-sm"
                  placeholder="Cuéntanos lo que quieras"
                />
              </label>
              {error && <p className="text-sm text-destructive">{error}</p>}
              <Button className="w-full" disabled={score === null || sending} onClick={submit}>
                {sending ? "Enviando…" : "Enviar respuesta"}
              </Button>
            </div>
          )}
        </div>
      </div>
    </main>
  );
}
