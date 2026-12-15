"use client";

import { useState } from "react";
import { useSearchParams } from "next/navigation";

export type PublicLang = "es" | "en";

/**
 * Language for the public transactional pages (booking, meeting, signature, intake).
 * Spanish is the default; English is selected with ?lang=en or the on-page toggle.
 */
export function usePublicLang(): [PublicLang, (lang: PublicLang) => void] {
  const params = useSearchParams();
  const [lang, setLang] = useState<PublicLang>(params.get("lang") === "en" ? "en" : "es");
  return [lang, setLang];
}

export function LanguageToggle({ lang, onChange }: { lang: PublicLang; onChange: (lang: PublicLang) => void }) {
  return (
    <div className="flex justify-end gap-1 text-xs">
      {(["es", "en"] as const).map((option) => (
        <button key={option} type="button" onClick={() => onChange(option)}
          className={`rounded-full px-2 py-1 uppercase ${lang === option ? "bg-muted font-semibold" : "text-muted-foreground hover:bg-muted/60"}`}>
          {option}
        </button>
      ))}
    </div>
  );
}
