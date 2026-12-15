import type { Metadata } from "next";

const title = "Agenda tu reunión · GELYX Labs";
const description = "Elige día y hora para tu videollamada con GELYX Labs.";

export const metadata: Metadata = {
  title,
  description,
  openGraph: { title, description, siteName: "GELYX Labs", type: "website" },
};

export default function Layout({ children }: { children: React.ReactNode }) {
  return children;
}
