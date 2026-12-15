import type { Metadata } from "next";

const title = "Insumos de tu proyecto · GELYX Labs";
const description = "Completa la información necesaria para iniciar el desarrollo de tu proyecto con GELYX Labs.";

export const metadata: Metadata = {
  title,
  description,
  openGraph: { title, description, siteName: "GELYX Labs", type: "website" },
};

export default function Layout({ children }: { children: React.ReactNode }) {
  return children;
}
