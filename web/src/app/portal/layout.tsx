import { LogoutButton } from "@/components/layout/logout-button";
import { getSession } from "@/lib/auth/get-session";

export default async function PortalLayout({ children }: Readonly<{ children: React.ReactNode }>) {
  const session = await getSession("/portal");

  return (
    <div className="min-h-screen bg-background text-foreground">
      <header className="border-b border-border bg-card">
        <div className="mx-auto flex max-w-4xl items-center justify-between gap-4 px-6 py-4">
          <div className="flex items-center gap-3">
            <img src="/brand/logo.png" alt="GELYX Labs" className="h-8" />
            <span className="hidden text-sm text-muted-foreground sm:block">Portal del cliente</span>
          </div>
          <div className="flex items-center gap-3">
            <span className="hidden text-sm sm:block">{session.fullName}</span>
            <LogoutButton />
          </div>
        </div>
      </header>
      <main className="mx-auto max-w-4xl px-6 py-10">{children}</main>
    </div>
  );
}
