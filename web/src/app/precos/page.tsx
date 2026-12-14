import type { Metadata } from "next";
import Link from "next/link";
import { Pricing } from "@/features/landing/components/pricing";
import { QuoteSection } from "@/features/landing/components/quote-section";

export const metadata: Metadata = {
  title: "Precios | GELYX Labs",
  description: "Paquetes y precios de GELYX Labs según el catálogo 2026.",
};

export default function PreciosPage() {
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
      <Pricing />
      <QuoteSection />
    </main>
  );
}
