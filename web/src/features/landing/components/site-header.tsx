import Link from "next/link";
import { useTranslations } from "next-intl";
import { buttonVariants } from "@/components/ui/button";
import { LocaleSwitcher } from "@/components/layout/locale-switcher";
import { ThemeToggle } from "@/components/layout/theme-toggle";

/** Shared public header: sticky menu on the landing, prices and quote calculator. */
export function SiteHeader() {
  const t = useTranslations("landing.nav");
  const links = [
    { href: "/#servicios", label: t("services") },
    { href: "/#portafolio", label: t("portfolio") },
    { href: "/precios", label: t("pricing") },
    { href: "/cotizador", label: t("calculator") },
    { href: "/#proceso", label: t("process") },
    { href: "/#cotizacion", label: t("quote") },
  ];

  return (
    <header className="sticky top-0 z-[var(--z-app-header)] border-b border-border bg-background/90 backdrop-blur">
      <div className="mx-auto flex max-w-7xl flex-wrap items-center justify-between gap-3 px-6 py-4">
        <Link href="/" className="flex items-center gap-3">
          <img src="/brand/isotipo-transparente.png" alt="GELYX Labs" className="h-9 w-9" />
          <span className="font-heading text-xl font-bold tracking-tight">GELYX Labs</span>
        </Link>
        <nav className="hidden items-center gap-8 text-sm md:flex" aria-label={t("mainNavigation")}>
          {links.map((link) => (
            <Link key={link.href} href={link.href} className="text-muted-foreground hover:text-foreground">
              {link.label}
            </Link>
          ))}
        </nav>
        <div className="flex items-center gap-2">
          <ThemeToggle />
          <LocaleSwitcher compact />
          <Link href="/login" className={buttonVariants({ variant: "outline", size: "sm" })}>{t("login")}</Link>
          <Link href="/#cotizacion" className={`${buttonVariants({ size: "sm" })} hidden sm:inline-flex`}>{t("quoteProject")}</Link>
        </div>
      </div>
    </header>
  );
}
