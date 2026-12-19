import type { Metadata } from "next";
import { getPublicCatalog } from "@/features/catalog/services/public-catalog";
import { QuoteCalculator } from "@/features/landing/components/quote-calculator";
import { SiteHeader } from "@/features/landing/components/site-header";
import { SiteFooter } from "@/features/landing/components/footer";
import { GelyxAiChatWidget } from "@/features/gelyx-ai/components/chat-widget";
import { QuoteSection } from "@/features/landing/components/quote-section";

export const metadata: Metadata = {
  title: "Cotizador | GELYX Labs",
  description: "Calcula el costo de tu proyecto con el cotizador interactivo de GELYX Labs.",
};

export default async function CotizadorPage() {
  const catalog = await getPublicCatalog();
  return (
    <main className="min-h-screen bg-background text-foreground">
      <SiteHeader />
      <QuoteCalculator catalog={catalog} />
      <QuoteSection />
      <SiteFooter />
      <GelyxAiChatWidget />
    </main>
  );
}
