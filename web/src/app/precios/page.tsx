import type { Metadata } from "next";
import { Pricing } from "@/features/landing/components/pricing";
import { SiteHeader } from "@/features/landing/components/site-header";
import { SiteFooter } from "@/features/landing/components/footer";
import { GelyxAiChatWidget } from "@/features/gelyx-ai/components/chat-widget";
import { QuoteSection } from "@/features/landing/components/quote-section";

export const metadata: Metadata = {
  title: "Precios | GELYX Labs",
  description: "Paquetes y precios de GELYX Labs según el catálogo 2026.",
};

export default function PreciosPage() {
  return (
    <main className="min-h-screen bg-background text-foreground">
      <SiteHeader />
      <Pricing />
      <QuoteSection />
      <SiteFooter />
      <GelyxAiChatWidget />
    </main>
  );
}
