import type { Metadata } from "next";
import Link from "next/link";

export const metadata: Metadata = {
  title: "Aviso de Privacidad | GELYX Labs",
  description: "Aviso de privacidad de GELYX Labs sobre el tratamiento de datos personales.",
};

const updated = "14 de diciembre de 2026";

export default function PrivacyPage() {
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
        <h1 className="mt-3 font-heading text-4xl font-bold tracking-tight">Aviso de Privacidad</h1>
        <p className="mt-2 text-sm text-muted-foreground">Última actualización: {updated}</p>

        <div className="mt-10 space-y-8 text-sm leading-7 text-muted-foreground">
          <section>
            <h2 className="font-heading text-lg font-semibold text-foreground">1. Responsable</h2>
            <p className="mt-2">
              <strong className="text-foreground">GELYX Labs</strong> (en adelante, &quot;GELYX Labs&quot;), con domicilio en México, es responsable del
              tratamiento de los datos personales que nos proporciones. Para cualquier asunto relacionado con este aviso puedes
              contactarnos en <a className="text-[var(--brand-cyan)] underline" href="mailto:gelyxlabs@gmail.com">gelyxlabs@gmail.com</a>.
            </p>
          </section>

          <section>
            <h2 className="font-heading text-lg font-semibold text-foreground">2. Datos personales que recabamos</h2>
            <p className="mt-2">Podemos recabar los siguientes datos cuando llenas nuestro formulario de cotización o nos contactas:</p>
            <ul className="mt-2 list-disc space-y-1 pl-5">
              <li>Nombre completo.</li>
              <li>Correo electrónico.</li>
              <li>Número de teléfono o WhatsApp.</li>
              <li>Nombre de la empresa o proyecto (opcional).</li>
              <li>Información sobre tu proyecto: tipo de servicio, presupuesto estimado, tiempos y mensaje/descripción.</li>
              <li>Datos técnicos básicos de navegación (como dirección IP, navegador y páginas visitadas) cuando corresponda por el uso del sitio.</li>
            </ul>
            <p className="mt-2">No solicitamos datos personales sensibles a través del sitio.</p>
          </section>

          <section>
            <h2 className="font-heading text-lg font-semibold text-foreground">3. Finalidades del tratamiento</h2>
            <p className="mt-2">Utilizamos tus datos para las siguientes finalidades primarias:</p>
            <ul className="mt-2 list-disc space-y-1 pl-5">
              <li>Atender tu solicitud de cotización o contacto y elaborar propuestas.</li>
              <li>Comunicarnos contigo por correo, teléfono o WhatsApp para dar seguimiento a tu proyecto.</li>
              <li>Agendar reuniones o llamadas cuando lo solicites.</li>
              <li>Prestar, administrar y dar soporte a los servicios contratados.</li>
              <li>Brindar los planes de soporte y mantenimiento (Esencial, Negocio y Premium) contratados, con respaldo mensual, monitoreo de disponibilidad, actualizaciones de seguridad y reporte mensual en los niveles superiores.</li>
            </ul>
            <p className="mt-2">De manera secundaria, podemos usarlos para mejorar nuestro sitio y servicios. Si no deseas que se usen con fines secundarios, escríbenos a <a className="text-[var(--brand-cyan)] underline" href="mailto:gelyxlabs@gmail.com">gelyxlabs@gmail.com</a>.</p>
          </section>

          <section>
            <h2 className="font-heading text-lg font-semibold text-foreground">4. Transferencias</h2>
            <p className="mt-2">
              No vendemos tus datos personales. Solo podremos compartirlos con proveedores que nos ayudan a operar (por ejemplo, servicios de alojamiento, correo o herramientas de comunicación) bajo obligaciones de confidencialidad, o cuando lo exija una autoridad competente.
            </p>
          </section>

          <section>
            <h2 className="font-heading text-lg font-semibold text-foreground">5. Derechos ARCO y revocación</h2>
            <p className="mt-2">
              Tienes derecho a acceder, rectificar, cancelar u oponerte al tratamiento de tus datos (derechos ARCO), así como a revocar tu consentimiento o limitar su uso. Para ejercerlos, envía una solicitud a <a className="text-[var(--brand-cyan)] underline" href="mailto:gelyxlabs@gmail.com">gelyxlabs@gmail.com</a> indicando tu nombre, el derecho que deseas ejercer y una descripción de tu solicitud. Responderemos en los plazos previstos por la legislación aplicable.
            </p>
          </section>

          <section>
            <h2 className="font-heading text-lg font-semibold text-foreground">6. Cookies y tecnologías similares</h2>
            <p className="mt-2">
              Nuestro sitio puede utilizar cookies o tecnologías similares necesarias para su funcionamiento y para comprender de forma general el uso del sitio. Puedes configurar tu navegador para rechazarlas; algunas funciones podrían no operar correctamente.
            </p>
          </section>

          <section>
            <h2 className="font-heading text-lg font-semibold text-foreground">7. Seguridad</h2>
            <p className="mt-2">
              Implementamos medidas administrativas y técnicas razonables para proteger tus datos contra daño, pérdida, alteración, destrucción o uso no autorizado.
            </p>
          </section>

          <section>
            <h2 className="font-heading text-lg font-semibold text-foreground">8. Cambios a este aviso</h2>
            <p className="mt-2">
              Podemos actualizar este aviso de privacidad. La versión vigente estará siempre disponible en esta página, con la fecha de última actualización indicada.
            </p>
          </section>
        </div>
      </div>

      <footer className="border-t border-border px-6 py-8 text-center text-xs text-muted-foreground">
        © {new Date().getFullYear()} GELYX Labs. <Link href="/terminos" className="underline hover:text-foreground">Términos y condiciones</Link>
      </footer>
    </main>
  );
}
