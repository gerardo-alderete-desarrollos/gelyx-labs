"use client";

import { useMemo, useState } from "react";
import { useMutation, useQueryClient } from "@tanstack/react-query";
import { useTranslations } from "next-intl";
import { Button } from "@/components/ui/button";
import { Input } from "@/components/ui/input";
import { Can } from "@/features/auth/components/can";
import { catalogQueryKey, useCatalog } from "@/features/catalog/hooks/use-catalog";
import { catalogService } from "@/features/catalog/services/catalog.service";
import type { CatalogItem, CatalogItemInput, CatalogKind } from "@/features/catalog/types/catalog.types";
import { notify } from "@/lib/notify";

type Row = CatalogItemInput & { rowId: string; persisted: boolean };

const kinds: CatalogKind[] = ["package", "extra", "support"];

const kindLabels: Record<CatalogKind, "catalogKindPackage" | "catalogKindExtra" | "catalogKindSupport"> = {
  package: "catalogKindPackage",
  extra: "catalogKindExtra",
  support: "catalogKindSupport",
};

function validateRows(rows: Row[]): string | null {
  if (!rows.some((row) => row.kind === "package" && row.isActive)) return "catalogErrorNoPackage";
  if (rows.some((row) => row.name.trim().length === 0)) return "catalogErrorEmptyName";
  if (rows.some((row) => !/^[a-z0-9][a-z0-9-]*$/.test(row.key))) return "catalogErrorInvalidKey";
  if (rows.some((row) => row.price < 0)) return "catalogErrorPrice";

  const seen = new Set<string>();
  for (const row of rows) {
    const id = `${row.kind}:${row.key}`;
    if (seen.has(id)) return "catalogErrorDuplicate";
    seen.add(id);
  }

  return null;
}

export function CatalogSection() {
  const t = useTranslations("settings");
  const common = useTranslations("common");
  const query = useCatalog();

  if (query.isPending) return <div className="h-64 animate-pulse rounded-2xl bg-muted" aria-label={t("catalogLoading")} />;
  if (query.isError) {
    return (
      <section role="alert" className="rounded-2xl border border-destructive/30 bg-card p-8 text-center">
        <p className="text-destructive">{t("catalogLoadError")}</p>
        <Button className="mt-4" variant="outline" onClick={() => void query.refetch()}>{common("retry")}</Button>
      </section>
    );
  }

  return <CatalogEditor items={query.data} />;
}

function CatalogEditor({ items }: Readonly<{ items: CatalogItem[] }>) {
  const t = useTranslations("settings");
  const queryClient = useQueryClient();
  const [rows, setRows] = useState<Row[]>(() => items.map((item) => ({ ...item, rowId: item.id, persisted: true })));

  const validationError = useMemo(() => validateRows(rows), [rows]);
  const mutation = useMutation({
    mutationFn: (inputs: CatalogItemInput[]) => catalogService.save(inputs),
    onSuccess: async () => {
      await queryClient.invalidateQueries({ queryKey: catalogQueryKey });
      notify.success(t("catalogSaved"));
    },
    onError: (error) => notify.error(error),
  });

  function update(rowId: string, patch: Partial<CatalogItemInput>) {
    setRows((current) => current.map((row) => (row.rowId === rowId ? { ...row, ...patch } : row)));
  }

  function add(kind: CatalogKind) {
    setRows((current) => [
      ...current,
      {
        rowId: `new-${kind}-${Date.now()}-${current.length}`,
        persisted: false,
        kind,
        key: "",
        name: "",
        price: 0,
        isActive: true,
        sortOrder: current.filter((row) => row.kind === kind).length * 10 + 10,
      },
    ]);
  }

  function remove(row: Row) {
    if (row.persisted && !window.confirm(t("catalogRemoveConfirm"))) return;
    setRows((current) => current.filter((candidate) => candidate.rowId !== row.rowId));
  }

  return (
    <section className="space-y-5 rounded-2xl border bg-card p-6">
      <header>
        <h2 className="text-lg font-semibold">{t("catalogSection")}</h2>
        <p className="text-sm text-muted-foreground">{t("catalogSectionHint")}</p>
      </header>

      {kinds.map((kind) => {
        const kindRows = rows
          .filter((row) => row.kind === kind)
          .sort((left, right) => left.sortOrder - right.sortOrder || left.name.localeCompare(right.name));

        return (
          <div key={kind} className="space-y-2">
            <div className="flex items-center justify-between gap-4">
              <h3 className="text-sm font-semibold">{t(kindLabels[kind])}</h3>
              <Can permission="settings.update">
                <Button type="button" size="sm" variant="outline" onClick={() => add(kind)}>{t("catalogAdd")}</Button>
              </Can>
            </div>

            {kindRows.length === 0 && <p className="text-sm text-muted-foreground">{t("catalogEmpty")}</p>}

            {kindRows.map((row) => (
              <div key={row.rowId} className="grid items-end gap-2 rounded-lg border p-3 sm:grid-cols-[1fr_1.4fr_7rem_4.5rem_5rem_auto]">
                <label className="space-y-1">
                  <span className="text-xs text-muted-foreground">{t("catalogKey")}</span>
                  {row.persisted
                    ? <p className="h-9 truncate rounded-md border border-transparent px-1 py-2 font-mono text-xs">{row.key}</p>
                    : <Input value={row.key} placeholder="mi-extra" onChange={(event) => update(row.rowId, { key: event.target.value.toLowerCase().trim() })} />}
                </label>
                <label className="space-y-1">
                  <span className="text-xs text-muted-foreground">{t("catalogName")}</span>
                  <Input value={row.name} onChange={(event) => update(row.rowId, { name: event.target.value })} />
                </label>
                <label className="space-y-1">
                  <span className="text-xs text-muted-foreground">{t("catalogPrice")}</span>
                  <Input type="number" min={0} step="0.01" value={row.price} onChange={(event) => update(row.rowId, { price: Number(event.target.value) })} />
                </label>
                <label className="flex h-9 items-center gap-2 text-sm">
                  <input type="checkbox" className="h-4 w-4 rounded border-input" checked={row.isActive} onChange={(event) => update(row.rowId, { isActive: event.target.checked })} />
                  {t("catalogActive")}
                </label>
                <label className="space-y-1">
                  <span className="text-xs text-muted-foreground">{t("catalogOrder")}</span>
                  <Input type="number" min={0} value={row.sortOrder} onChange={(event) => update(row.rowId, { sortOrder: Number.parseInt(event.target.value, 10) || 0 })} />
                </label>
                <Can permission="settings.update">
                  <Button type="button" size="sm" variant="ghost" onClick={() => remove(row)}>{t("catalogRemove")}</Button>
                </Can>
              </div>
            ))}
          </div>
        );
      })}

      {validationError && <p className="text-sm text-destructive">{t(validationError)}</p>}

      <Can permission="settings.update">
        <Button
          type="button"
          disabled={mutation.isPending || validationError !== null}
          onClick={() => mutation.mutate(rows.map((row) => ({ kind: row.kind, key: row.key, name: row.name, price: row.price, isActive: row.isActive, sortOrder: row.sortOrder })))}
        >
          {t("catalogSave")}
        </Button>
      </Can>
    </section>
  );
}
