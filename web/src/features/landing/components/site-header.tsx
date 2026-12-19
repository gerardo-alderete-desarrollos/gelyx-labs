import Link from "next/link";
import { buttonVariants } from "@/components/ui/button";
import { LocaleSwitcher } from "@/components/layout/locale-switcher";
import { ThemeToggle } from "@/components/layout/theme-toggle";

const links = [
  { href: "/#servicios", label: "Servicios" },
  { href: "/#portafolio", label: "Portafolio" },
  { href: "/precios", label: "Precios" },
  { href: "/cotizador", label: "Cotizador" },
  { href: "/#proceso", label: "Proceso" },
  { href: "/#cotizacion", label: "Cotización" },
];

/** Shared public header: same menu on the landing, prices and quote calculator. */
export function SiteHeader() {
  return (
    <header className="mx-auto flex max-w-7xl flex-wrap items-center justify-between gap-3 px-6 py-6">
      <Link href="/" className="flex items-center gap-3">
        <img src="/brand/isotipo-transparente.png" alt="GELYX Labs" className="h-9 w-9" />
        <span className="font-heading text-xl font-bold tracking-tight">GELYX Labs</span>
      </Link>
      <nav className="hidden items-center gap-8 text-sm md:flex" aria-label="Navegación principal">
        {links.map((link) => (
          <Link key={link.href} href={link.href} className="text-muted-foreground hover:text-foreground">
            {link.label}
          </Link>
        ))}
      </nav>
      <div className="flex items-center gap-2">
        <ThemeToggle />
        <LocaleSwitcher compact />
        <Link href="/login" className={buttonVariants({ variant: "outline", size: "sm" })}>Acceder</Link>
        <Link href="/#cotizacion" className={`${buttonVariants({ size: "sm" })} hidden sm:inline-flex`}>Cotizar proyecto</Link>
      </div>
    </header>
  );
}
