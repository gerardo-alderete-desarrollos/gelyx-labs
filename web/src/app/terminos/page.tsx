import type { Metadata } from "next";
import Link from "next/link";

export const metadata: Metadata = {
  title: "Términos y Condiciones | GELYX Labs",
  description: "Términos y condiciones de uso del sitio y de los servicios de GELYX Labs.",
};

const updated = "14 de diciembre de 2026";

export default function TermsPage() {
  return (
    <main className="min-h-screen bg-background text-foreground">
      <header className="border-b border-border bg-[#10152D] text-white">
        <div className="mx-auto flex max-w-5xl items-center justify-between px-6 py-5">
          <Link href="/" className="flex items-center gap-3">
            <img src="/brand/logo-light.png" alt="GELYX Labs" className="h-8" />
          </Link>
          <Link href="/" className="text-sm text-white/80 hover:text-white">Volver al inicio</Link>
        </div>
      </header>

      <div className="mx-auto max-w-3xl px-6 py-16">
        <p className="text-sm uppercase tracking-widest text-[var(--brand-cyan)]">Legal</p>
        <h1 className="mt-3 font-heading text-4xl font-bold tracking-tight">Términos y Condiciones</h1>
        <p className="mt-2 text-sm text-muted-foreground">Última actualización: {updated}</p>

        <div className="mt-10 space-y-8 text-sm leading-7 text-muted-foreground">
          <section>
            <h2 className="font-heading text-lg font-semibold text-foreground">1. Aceptación</h2>
            <p className="mt-2">
              Al acceder y utilizar el sitio web de <strong className="text-foreground">GELYX Labs</strong> (https://gelyxs-labs.vercel.app) aceptas estos Términos y Condiciones. Si no estás de acuerdo, te pedimos no utilizar el sitio.
            </p>
          </section>

          <section>
            <h2 className="font-heading text-lg font-semibold text-foreground">2. Servicios y cotizaciones</h2>
            <p className="mt-2">
              La información, precios y paquetes mostrados en este sitio son de carácter informativo y representan precios &quot;desde&quot; antes de IVA. No constituyen una oferta vinculante. El precio final, alcance, tiempos y entregables se confirman únicamente mediante una propuesta o cotización formal aceptada por escrito por ambas partes.
            </p>
          </section>

          <section>
            <h2 className="font-heading text-lg font-semibold text-foreground">3. Alcance, pagos y entregas</h2>
            <ul className="mt-2 list-disc space-y-1 pl-5">
              <li>Los proyectos se desarrollan conforme al alcance acordado por escrito; cualquier cambio o funcionalidad adicional se cotiza por separado.</li>
              <li>Salvo pacto distinto, los proyectos se manejan con un esquema de anticipo y liquidación contra entrega (por ejemplo 70% / 30%).</li>
              <li>Los tiempos de entrega son estimados y dependen de la entrega oportuna de información, accesos y aprobaciones por parte del cliente.</li>
              <li>El dominio, hosting, correo, licencias de terceros, comisiones de pasarelas de pago y pauta publicitaria no están incluidos salvo que se indique expresamente.</li>
            </ul>
          </section>

          <section>
            <h2 className="font-heading text-lg font-semibold text-foreground">4. Propiedad intelectual</h2>
            <p className="mt-2">
              Los contenidos, marcas, diseños y materiales de este sitio son propiedad de GELYX Labs o se usan con autorización. Respecto a los proyectos desarrollados para clientes, la titularidad y licencias de uso se definirán en la propuesta o contrato correspondiente. GELYX Labs podrá mostrar los trabajos realizados como parte de su portafolio, salvo acuerdo de confidencialidad en contrario.
            </p>
          </section>

          <section>
            <h2 className="font-heading text-lg font-semibold text-foreground">5. Responsabilidades del cliente</h2>
            <p className="mt-2">
              El cliente es responsable de contar con los derechos sobre los textos, imágenes, logotipos y materiales que proporcione, así como de la veracidad de la información de su negocio y del uso que dé a los entregables.
            </p>
          </section>

          <section>
            <h2 className="font-heading text-lg font-semibold text-foreground">6. Limitación de responsabilidad</h2>
            <p className="mt-2">
              GELYX Labs no garantiza resultados comerciales específicos (ventas, posicionamiento o tráfico) derivados del uso del sitio o de los desarrollos. En ningún caso seremos responsables por daños indirectos, incidentales o lucro cesante derivados del uso del sitio o de servicios de terceros (proveedores de hosting, pasarelas de pago, plataformas, etc.).
            </p>
          </section>

          <section>
            <h2 className="font-heading text-lg font-semibold text-foreground">7. Garantía y soporte</h2>
            <p className="mt-2">
              Salvo que se acuerde lo contrario, los desarrollos incluyen una garantía limitada (por ejemplo 30 días) para corregir errores atribuibles al desarrollo, sin cubrir cambios de alcance, nuevos requerimientos o fallas por terceros.
            </p>
            <p className="mt-2">
              Los planes de soporte y mantenimiento (Esencial, Negocio y Premium) incluyen respaldo mensual, monitoreo de disponibilidad y actualizaciones de seguridad de plugins, núcleo y tema; los planes Negocio y Premium incluyen además un reporte mensual. La garantía de corrección de 90 días se aplica a las correcciones ya realizadas: durante ese periodo el plan Esencial de soporte permanece vigente; una vez cumplido el plazo, el cliente deberá elegir un plan si desea continuar con soporte.
            </p>
          </section>

          <section>
            <h2 className="font-heading text-lg font-semibold text-foreground">8. Enlaces a terceros</h2>
            <p className="mt-2">
              Este sitio puede contener enlaces a sitios de terceros. GELYX Labs no controla ni es responsable de su contenido o políticas.
            </p>
          </section>

          <section>
            <h2 className="font-heading text-lg font-semibold text-foreground">9. Modificaciones</h2>
            <p className="mt-2">
              Podemos modificar estos términos en cualquier momento. La versión vigente se publicará en esta página con su fecha de actualización.
            </p>
          </section>

          <section>
            <h2 className="font-heading text-lg font-semibold text-foreground">10. Contacto y ley aplicable</h2>
            <p className="mt-2">
              Para cualquier duda sobre estos términos, contáctanos en <a className="text-[var(--brand-cyan)] underline" href="mailto:gelyxlabs@gmail.com">gelyxlabs@gmail.com</a>. Estos términos se interpretan conforme a las leyes aplicables en los Estados Unidos Mexicanos.
            </p>
          </section>
        </div>
      </div>

      <footer className="border-t border-border px-6 py-8 text-center text-xs text-muted-foreground">
        © {new Date().getFullYear()} GELYX Labs. <Link href="/privacidad" className="underline hover:text-foreground">Aviso de privacidad</Link>
      </footer>
    </main>
  );
}
