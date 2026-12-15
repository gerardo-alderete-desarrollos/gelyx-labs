import { MeetingsPage } from "@/features/meetings/components/meetings-page";
import { requireModule } from "@/lib/auth/get-session";
import { getTranslations } from "next-intl/server";

export async function generateMetadata() {
  const t = await getTranslations("meetings");
  return { title: t("metadata") };
}

export default async function Page() {
  await requireModule("meetings");
  return <MeetingsPage />;
}
