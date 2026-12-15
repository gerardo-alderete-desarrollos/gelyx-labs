"use client";

import { useEffect, useState } from "react";
import Link from "next/link";
import { Input } from "@/components/ui/input";
import { useTranslations } from "next-intl";

type Hit = { id: string; title: string; subtitle: string; kind: string; href: string };
type Results = { leads: Hit[]; clientProjects: Hit[]; meetings: Hit[] };

export function GlobalSearch() {
  const t = useTranslations("pages.dashboard.search");
  const [term, setTerm] = useState("");
  const [results, setResults] = useState<Results | null>(null);

  useEffect(() => {
    let cancelled = false;
    const timer = setTimeout(async () => {
      if (term.trim().length < 2) {
        setResults(null);
        return;
      }
      const res = await fetch(`/api/dashboard/search?q=${encodeURIComponent(term.trim())}`);
      if (cancelled || !res.ok) return;
      setResults((await res.json()) as Results);
    }, 300);
    return () => { cancelled = true; clearTimeout(timer); };
  }, [term]);

  const groups: { key: keyof Results; label: string }[] = [
    { key: "leads", label: t("leads") },
    { key: "clientProjects", label: t("clientProjects") },
    { key: "meetings", label: t("meetings") },
  ];
  const hasResults = results && groups.some((g) => results[g.key].length > 0);

  return (
    <div className="space-y-3">
      <Input placeholder={t("placeholder")} value={term} onChange={(e) => setTerm(e.target.value)} className="max-w-xl" />
      {results && (
        <div className="max-w-xl space-y-3 rounded-2xl border border-border bg-card p-4">
          {!hasResults && <p className="text-sm text-muted-foreground">{t("empty")}</p>}
          {groups.map((group) => {
            const hits = results[group.key];
            if (hits.length === 0) return null;
            return (
              <div key={group.key}>
                <p className="text-xs font-semibold uppercase tracking-wide text-muted-foreground">{group.label}</p>
                <ul className="mt-1 space-y-1 text-sm">
                  {hits.map((hit) => (
                    <li key={hit.id}>
                      <Link href={hit.href} className="flex items-baseline justify-between gap-3 rounded-lg px-2 py-1.5 hover:bg-muted">
                        <span className="font-medium">{hit.title}</span>
                        <span className="truncate text-xs text-muted-foreground">{hit.subtitle}</span>
                      </Link>
                    </li>
                  ))}
                </ul>
              </div>
            );
          })}
        </div>
      )}
    </div>
  );
}
