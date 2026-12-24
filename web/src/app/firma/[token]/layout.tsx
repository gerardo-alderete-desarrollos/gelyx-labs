import type { Metadata } from "next";
import { getTranslations } from "next-intl/server";

export async function generateMetadata(): Promise<Metadata> {
  const t = await getTranslations("contract");
  return {
    title: `${t("firmaTitle")} · GELYX Labs`,
    description: t("firmaDescription"),
    openGraph: { title: `${t("firmaTitle")} · GELYX Labs`, description: t("firmaDescription"), siteName: "GELYX Labs", type: "website" },
  };
}

export default function Layout({ children }: { children: React.ReactNode }) {
  return children;
}
