import type { Metadata } from "next";

const title = "Tu reunión · GELYX Labs";
const description = "Consulta, reprograma o cancela tu reunión con GELYX Labs.";

export const metadata: Metadata = {
  title,
  description,
  openGraph: { title, description, siteName: "GELYX Labs", type: "website" },
};

export default function Layout({ children }: { children: React.ReactNode }) {
  return children;
}
