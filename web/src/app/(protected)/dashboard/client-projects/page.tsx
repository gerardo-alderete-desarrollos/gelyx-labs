import { ClientProjectsPage } from "@/features/client-projects/components/client-projects-page";
import { requireModule } from "@/lib/auth/get-session";
import { getTranslations } from "next-intl/server";

export async function generateMetadata() {
  const t = await getTranslations("clientProjects");
  return { title: t("metadata") };
}

export default async function Page() {
  await requireModule("client-projects");
  return <ClientProjectsPage />;
}
