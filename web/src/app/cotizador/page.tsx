import type { Metadata } from "next";
import Link from "next/link";
import { getPublicCatalog } from "@/features/catalog/services/public-catalog";
import { QuoteCalculator } from "@/features/landing/components/quote-calculator";
import { QuoteSection } from "@/features/landing/components/quote-section";

export const metadata: Metadata = {
  title: "Cotizador | GELYX Labs",
  description: "Calcula el costo de tu proyecto con el cotizador interactivo de GELYX Labs.",
};

export default async function CotizadorPage() {
  const catalog = await getPublicCatalog();
  return (
    <main className="min-h-screen bg-background text-foreground">
      <header className="border-b border-border bg-[#10152D] text-white">
        <div className="mx-auto flex max-w-5xl items-center justify-between px-6 py-5">
          <Link href="/" className="flex items-center gap-3">
            <img src="/brand/logo-light.png" alt="GELYX Labs" className="h-8" />
          </Link>
          <Link href="/" className="text-sm text-white/80 hover:text-white">Volver al inicio</Link>
        </div>
      </header>
      <QuoteCalculator catalog={catalog} />
      <QuoteSection />
    </main>
  );
}
