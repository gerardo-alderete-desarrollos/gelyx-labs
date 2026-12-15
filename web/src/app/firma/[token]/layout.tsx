import type { Metadata } from "next";

const title = "Cotización final · GELYX Labs";
const description = "Revisa y firma digitalmente tu cotización con GELYX Labs.";

export const metadata: Metadata = {
  title,
  description,
  openGraph: { title, description, siteName: "GELYX Labs", type: "website" },
};

export default function Layout({ children }: { children: React.ReactNode }) {
  return children;
}
