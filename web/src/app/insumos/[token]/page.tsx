"use client";

import { useEffect, useMemo, useRef, useState } from "react";
import { useParams } from "next/navigation";
import { Button } from "@/components/ui/button";
import { Input } from "@/components/ui/input";
import { LanguageToggle, usePublicLang, type PublicLang } from "@/features/public-i18n/use-public-lang";

type IntakeItem = { id: string; category: string; key: string; label: string; value: string | null; status: string; isRequired: boolean; sortOrder: number };
type Intake = { projectName: string; status: string; isSubmitted: boolean; items: IntakeItem[] };

const categoryLabels: Record<PublicLang, Record<string, string>> = {
  es: { identity: "Identidad corporativa", texts: "Textos", images: "Imágenes", products: "Productos y servicios", domain: "Dominio", access: "Accesos", references: "Referencias", functionality: "Funcionalidad" },
  en: { identity: "Brand identity", texts: "Texts", images: "Images", products: "Products and services", domain: "Domain", access: "Access", references: "References", functionality: "Functionality" },
};

const T: Record<PublicLang, Record<string, string>> = {
  es: {
    title: "Insumos de tu proyecto", project: "Proyecto", progress: "{done}/{total} obligatorios completados",
    intro: "{t.intro}",
    thanks: "{t.thanks}",
    link: "Contenido o enlace (https://…)", save: "Guardar", saving: "Guardando…",
    upload: "o sube un archivo (PDF, PNG, JPG, WebP hasta 5 MB)", selectFile: "Seleccionar archivo", dropHint: "Arrastra el archivo aquí", missingItem: "Este insumo obligatorio está vacío: sube un archivo o escribe un enlace.", uploadError: "No se pudo subir el archivo. Intenta de nuevo.", categoryProgress: "{done}/{total} obligatorios", viewFile: "Ver archivo", removeFile: "Quitar archivo", submit: "Enviar insumos completos", submitting: "Enviando…",
    notFound: "Este enlace de insumos no existe o fue eliminado.", saveError: "No se pudo guardar el insumo. Intenta de nuevo.",
    pendingRequired: "Aún faltan insumos obligatorios por completar.", submitError: "No se pudo enviar.",
    statuses: JSON.stringify({ pending: "Pendiente", received: "Recibido", approved: "Aprobado", not_applicable: "No aplica" }),
  },
  en: {
    title: "Project intake", project: "Project", progress: "{done}/{total} required items completed",
    intro: "Fill each item with the content or a link (Drive, Dropbox, etc.). You can save in parts: your answers are stored.",
    thanks: "Thank you! We received your intake. The GELYX Labs team will review it and contact you if anything is missing.",
    link: "Content or link (https://…)", save: "Save", saving: "Saving…",
    upload: "or upload a file (PDF, PNG, JPG, WebP up to 5 MB)", selectFile: "Choose file", dropHint: "Drag and drop the file here", missingItem: "This required item is missing: upload a file or write a link.", uploadError: "The file could not be uploaded. Try again.", categoryProgress: "{done}/{total} required", viewFile: "View file", removeFile: "Remove file", submit: "Submit complete intake", submitting: "Submitting…",
    notFound: "This intake link does not exist or was removed.", saveError: "Could not save the item. Try again.",
    pendingRequired: "Some required items are still missing.", submitError: "Could not submit.",
    statuses: JSON.stringify({ pending: "Pending", received: "Received", approved: "Approved", not_applicable: "N/A" }),
  },
};

const categoryOrder = ["identity", "texts", "images", "products", "domain", "access", "references", "functionality"];

/** Values pointing to a file uploaded through the public files endpoint. */
const isFileUrl = (value: string | null | undefined): boolean => !!value && value.startsWith("/api/public/files/");

const isImageName = (name: string | undefined): boolean => !!name && /\.(png|jpe?g|webp)$/i.test(name);



export default function InsumosPage() {
  const params = useParams<{ token: string }>();
  const token = params.token;
  const [lang, setLang] = usePublicLang();
  const t = T[lang];
  const statusLabels = JSON.parse(t.statuses) as Record<string, string>;
  const fillText = (template: string, values: Record<string, string>) =>
    Object.entries(values).reduce((text, [key, value]) => text.replace(`{${key}}`, value), template);
  const [intake, setIntake] = useState<Intake | null>(null);
  const [drafts, setDrafts] = useState<Record<string, string>>({});
  const [error, setError] = useState<string | null>(null);
  const [saving, setSaving] = useState<string | null>(null);
  const [submitting, setSubmitting] = useState(false);
  const [uploading, setUploading] = useState<string | null>(null);
  const [dropTarget, setDropTarget] = useState<string | null>(null);
  const [uploadErrors, setUploadErrors] = useState<Record<string, string>>({});
  const [fileNames, setFileNames] = useState<Record<string, string>>({});
  const [collapsed, setCollapsed] = useState<Record<string, boolean>>({});
  const fileInputs = useRef<Record<string, HTMLInputElement | null>>({});

  useEffect(() => {
    fetch(`/api/public/intake/${encodeURIComponent(token)}`)
      .then(async (res) => {
        if (!res.ok) throw new Error(((await res.json().catch(() => null)) as { code?: string } | null)?.code ?? "request_failed");
        return res.json() as Promise<Intake>;
      })
      .then((data) => {
        setIntake(data);
        setDrafts(Object.fromEntries(data.items.map((i) => [i.id, i.value ?? ""])));
      })
      .catch((err: Error) => setError(err.message));
  }, [token]);

  const grouped = useMemo(() => {
    const map = new Map<string, IntakeItem[]>();
    for (const item of intake?.items ?? []) {
      map.set(item.category, [...(map.get(item.category) ?? []), item]);
    }
    return [...map.entries()].sort((a, b) => categoryOrder.indexOf(a[0]) - categoryOrder.indexOf(b[0]));
  }, [intake]);

  // An item is complete when it has a saved status or a non-empty value in the form.
  const isComplete = (i: IntakeItem) => i.status === "received" || i.status === "approved" || !!(drafts[i.id] ?? "").trim();
  const required = intake?.items.filter((i) => i.isRequired) ?? [];
  const requiredDone = required.filter(isComplete).length;
  // Required items with no text and no uploaded file are missing.
  const missingRequiredIds = new Set((intake?.items ?? []).filter((i) => i.isRequired && !isComplete(i)).map((i) => i.id));

  async function saveValue(item: IntakeItem, value: string) {
    setSaving(item.id);
    try {
      const res = await fetch(`/api/public/intake/${encodeURIComponent(token)}/items/${item.id}`, {
        method: "PUT",
        headers: { "Content-Type": "application/json" },
        body: JSON.stringify({ value }),
      });
      if (!res.ok) throw new Error("No se pudo guardar");
      const updated = (await res.json()) as IntakeItem;
      setIntake((prev) => prev && { ...prev, status: prev.status === "pending" ? "in_progress" : prev.status, items: prev.items.map((i) => (i.id === updated.id ? updated : i)) });
      setDrafts((d) => ({ ...d, [updated.id]: updated.value ?? "" }));
      return true;
    } catch {
      setError(t.saveError);
      return false;
    } finally {
      setSaving(null);
    }
  }

  async function save(item: IntakeItem) {
    await saveValue(item, drafts[item.id] ?? "");
  }

  async function removeFile(item: IntakeItem) {
    const cleared = await saveValue(item, "");
    if (!cleared) return;
    setFileNames((prev) => {
      const next = { ...prev };
      delete next[item.id];
      return next;
    });
  }

  async function upload(item: IntakeItem, file: File) {
    setUploading(item.id);
    try {
      const form = new FormData();
      form.append("file", file);
      const res = await fetch(`/api/public/intake/${encodeURIComponent(token)}/items/${item.id}/file`, { method: "POST", body: form });
      if (!res.ok) throw new Error("upload_failed");
      const updated = (await res.json()) as IntakeItem;
      setIntake((prev) => prev && { ...prev, status: prev.status === "pending" ? "in_progress" : prev.status, items: prev.items.map((i) => (i.id === updated.id ? updated : i)) });
      setDrafts((d) => ({ ...d, [updated.id]: updated.value ?? "" }));
      setFileNames((prev) => ({ ...prev, [updated.id]: file.name }));
      setUploadErrors((prev) => {
        if (!prev[updated.id]) return prev;
        const next = { ...prev };
        delete next[updated.id];
        return next;
      });
    } catch {
      setUploadErrors((prev) => ({ ...prev, [item.id]: t.uploadError }));
    } finally {
      setUploading(null);
    }
  }

  async function submit() {
    setSubmitting(true);
    try {
      const res = await fetch(`/api/public/intake/${encodeURIComponent(token)}/submit`, { method: "POST" });
      if (!res.ok) {
        const body = (await res.json().catch(() => null)) as { code?: string } | null;
        throw new Error(body?.code === "intake_required_pending" ? t.pendingRequired : t.submitError);
      }
      setIntake((await res.json()) as Intake);
    } catch (err) {
      setError((err as Error).message);
    } finally {
      setSubmitting(false);
    }
  }

  return (
    <main lang={lang} className="mx-auto min-h-screen max-w-3xl px-6 py-16">
      <LanguageToggle lang={lang} onChange={setLang} />
      <p className="text-sm uppercase tracking-widest text-[var(--brand-cyan, #0ea5e9)]">GELYX Labs</p>
      <h1 className="mt-2 font-heading text-3xl font-bold">{t.title}</h1>
      {intake && <p className="mt-2 text-muted-foreground">{t.project}: <span className="font-medium text-foreground">{intake.projectName}</span> · {fillText(t.progress, { done: String(requiredDone), total: String(required.length) })}</p>}

      {error && <div className="mt-6 rounded-xl border border-red-300 bg-red-50 p-4 text-sm text-red-800">{error === "intake_not_found" ? t.notFound : error}</div>}

      {intake?.isSubmitted ? (
        <div className="mt-8 rounded-2xl border border-border p-6 text-sm text-muted-foreground">
          {t.thanks}
        </div>
      ) : (
        <>
          <p className="mt-2 text-sm text-muted-foreground">
            {t.intro}
          </p>
          <div className="mt-8 space-y-8">
            {grouped.map(([category, items]) => {
              const requiredInCategory = items.filter((i) => i.isRequired);
              return (
              <section key={category}>
                <h2 className="font-heading text-lg font-semibold">
                  <button type="button" aria-expanded={!collapsed[category]}
                    onClick={() => setCollapsed((prev) => ({ ...prev, [category]: !prev[category] }))}
                    className="flex w-full flex-wrap items-baseline justify-between gap-2 text-left">
                    <span>{categoryLabels[lang][category] ?? category}</span>
                    <span className="flex items-center gap-2 text-xs font-normal text-muted-foreground">
                      {requiredInCategory.length > 0 && fillText(t.categoryProgress, { done: String(requiredInCategory.filter(isComplete).length), total: String(requiredInCategory.length) })}
                      <span aria-hidden>{collapsed[category] ? "▸" : "▾"}</span>
                    </span>
                  </button>
                </h2>
                {!collapsed[category] && <div className="mt-3 space-y-3">
                  {items.map((item) => (
                    <div key={item.id}
                      className={`rounded-xl border p-4 ${dropTarget === item.id ? "border-[var(--brand-cyan)] ring-1 ring-[var(--brand-cyan)]" : item.status === "approved" ? "border-emerald-300 bg-emerald-50/40" : "border-border"}`}
                      onDragOver={(e) => { e.preventDefault(); setDropTarget(item.id); }}
                      onDragLeave={(e) => { if (!e.currentTarget.contains(e.relatedTarget as Node)) setDropTarget(null); }}
                      onDrop={(e) => { e.preventDefault(); setDropTarget(null); const file = e.dataTransfer.files?.[0]; if (file) void upload(item, file); }}
                    >
                      <div className="flex flex-wrap items-center justify-between gap-2">
                        <p className="text-sm font-medium">{item.label}{item.isRequired && <span className="ml-1 text-red-600">*</span>}</p>
                        <span className={`rounded-full px-2 py-0.5 text-xs ${item.status === "approved" ? "bg-emerald-100 text-emerald-800" : item.status === "received" ? "bg-amber-100 text-amber-800" : "bg-muted text-muted-foreground"}`}>
                          {item.status === "approved" ? `✓ ${statusLabels[item.status] ?? item.status}` : statusLabels[item.status] ?? item.status}
                        </span>
                      </div>
                      <div className="mt-2 flex flex-wrap items-center gap-2">
                        <input ref={(el) => { fileInputs.current[item.id] = el; }} type="file" accept=".pdf,.png,.jpg,.jpeg,.webp" disabled={uploading === item.id}
                          onChange={(e) => { const file = e.target.files?.[0]; if (file) void upload(item, file); e.target.value = ""; }}
                          className="hidden" />
                        <Input aria-label={t.link} placeholder={t.link} value={fileNames[item.id] ?? drafts[item.id] ?? ""} onChange={(e) => setDrafts((d) => ({ ...d, [item.id]: e.target.value }))} className="flex-1" />
                        <Button size="sm" variant="outline" onClick={() => save(item)} disabled={saving === item.id}>{saving === item.id ? t.saving : t.save}</Button>
                        <Button size="sm" onClick={() => fileInputs.current[item.id]?.click()} disabled={uploading === item.id}>{t.selectFile}</Button>
                        {uploading === item.id && <span>…</span>}
                      </div>
                      <span className="text-xs text-muted-foreground">{t.upload}</span>
                      <div className="mt-1 rounded-lg border border-dashed px-2 py-1 text-xs text-muted-foreground">
                        {t.dropHint}
                      </div>
                      {isFileUrl(drafts[item.id]) && (
                        <div className="mt-2 flex flex-wrap items-center gap-3 rounded-lg bg-muted/40 px-2 py-1.5">
                          {isImageName(fileNames[item.id]) && (
                            // eslint-disable-next-line @next/next/no-img-element
                            <img src={drafts[item.id]} alt={fileNames[item.id]} className="h-12 w-12 rounded border border-border object-cover" />
                          )}
                          <a href={drafts[item.id]} target="_blank" rel="noreferrer" className="text-xs underline">{t.viewFile}</a>
                          <button type="button" onClick={() => void removeFile(item)} disabled={saving === item.id} className="text-xs text-red-600 underline disabled:opacity-50">{t.removeFile}</button>
                        </div>
                      )}
                      {missingRequiredIds.has(item.id) && <p className="mt-1 text-xs text-red-600">{t.missingItem}</p>}
                      {uploadErrors[item.id] && <p className="mt-1 text-xs text-red-600">{uploadErrors[item.id]}</p>}
                    </div>
                  ))}
                </div>}
              </section>
              );
            })}
          </div>
          <div className="mt-10 flex justify-end">
            <Button onClick={submit} disabled={submitting}>{submitting ? t.submitting : t.submit}</Button>
          </div>
        </>
      )}
    </main>
  );
}
