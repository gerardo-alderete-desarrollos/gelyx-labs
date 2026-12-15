"use client";

import { useEffect, useState } from "react";
import { useForm } from "react-hook-form";
import { zodResolver } from "@hookform/resolvers/zod";
import { z } from "zod";
import { Button } from "@/components/ui/button";
import { Input } from "@/components/ui/input";
import { notify } from "@/lib/notify";

const schema = z.object({
  name: z.string().min(2, "Nombre requerido"),
  email: z.string().email("Correo inválido"),
  phone: z.string().min(8, "Teléfono requerido (WhatsApp)"),
  company: z.string().optional(),
  projectType: z.string().min(1, "Selecciona un tipo de proyecto"),
  service: z.string().optional(),
  budget: z.string().optional(),
  timeline: z.string().optional(),
  preferredContact: z.string().optional(),
  meetingRequested: z.boolean().optional(),
  privacy: z.boolean().refine((value) => value, "Debes aceptar el aviso de privacidad"),
  message: z.string().min(10, "Cuéntanos un poco más sobre tu proyecto"),
});

type FormValues = z.infer<typeof schema>;

const projectTypes = [
  { value: "landing", label: "Landing page" },
  { value: "web", label: "Sitio web / corporativo" },
  { value: "ecommerce", label: "Tienda en línea" },
  { value: "sistema", label: "Sistema a la medida" },
  { value: "app", label: "App / producto digital" },
  { value: "otro", label: "Otro / no estoy seguro" },
];

const budgets = [
  "Menos de $3,000 MXN",
  "$3,000 – $6,000 MXN",
  "$6,000 – $10,000 MXN",
  "$10,000 – $20,000 MXN",
  "$20,000 – $50,000 MXN",
  "Más de $50,000 MXN",
  "Prefiero recibir propuesta",
];

type QuotePayload = {
  packageId?: string; packageName?: string; basePrice?: number;
  extras?: { id: string; label: string; price: number }[];
  scope?: string[];
  supportPlanId?: string; supportPlanName?: string; annualSupport?: boolean;
  subtotal?: number; currency?: string; generatedAt?: string;
};

export function QuoteForm() {
  const [pending, setPending] = useState(false);
  const [quote, setQuote] = useState<QuotePayload | null>(null);
  const form = useForm<FormValues>({
    resolver: zodResolver(schema),
    defaultValues: { name: "", email: "", phone: "", message: "", projectType: "", preferredContact: "whatsapp", meetingRequested: false, privacy: false },
  });

  useEffect(() => {
    const handler = (e: Event) => {
      const d = (e as CustomEvent<{ projectType?: string; budget?: string; message?: string; quote?: QuotePayload }>).detail;
      if (!d) return;
      if (d.projectType) form.setValue("projectType", d.projectType, { shouldValidate: true });
      if (d.budget) form.setValue("budget", d.budget);
      if (d.message) form.setValue("message", d.message);
      setQuote(d.quote ?? null);
    };
    window.addEventListener("gelyx:quote", handler as EventListener);
    return () => window.removeEventListener("gelyx:quote", handler as EventListener);
  }, [form]);

  async function onSubmit(values: FormValues) {
    setPending(true);
    try {
      const res = await fetch("/api/leads", {
        method: "POST",
        headers: { "Content-Type": "application/json" },
        body: JSON.stringify({ ...values, privacyAccepted: values.privacy, source: "landing", quote }),
        signal: AbortSignal.timeout(20000),
      });
      if (!res.ok) throw new Error("request_failed");
      notify.success("¡Gracias! Recibimos tu solicitud. Te contactaremos en menos de 24 horas hábiles.");
      form.reset({ name: "", email: "", phone: "", company: "", projectType: "", service: "", budget: "", timeline: "", preferredContact: "whatsapp", meetingRequested: false, privacy: false, message: "" });
    } catch {
      notify.error("No se pudo enviar la solicitud. Intenta de nuevo o escríbenos por WhatsApp.");
    } finally {
      setPending(false);
    }
  }

  const err = form.formState.errors;
  const selectCls = "flex h-9 w-full rounded-md border border-input bg-background px-3 py-1 text-sm shadow-xs focus-visible:outline-none focus-visible:ring-1 focus-visible:ring-ring";

  return (
    <form onSubmit={form.handleSubmit(onSubmit)} className="space-y-4 rounded-2xl border border-border bg-card p-6">
      <div className="grid gap-4 md:grid-cols-2">
        <div>
          <Input placeholder="Nombre completo *" {...form.register("name")} />
          {err.name && <p className="mt-1 text-xs text-destructive">{err.name.message}</p>}
        </div>
        <div>
          <Input placeholder="Correo *" type="email" {...form.register("email")} />
          {err.email && <p className="mt-1 text-xs text-destructive">{err.email.message}</p>}
        </div>
      </div>
      <div className="grid gap-4 md:grid-cols-2">
        <div>
          <Input placeholder="WhatsApp / Teléfono *" {...form.register("phone")} />
          {err.phone && <p className="mt-1 text-xs text-destructive">{err.phone.message}</p>}
        </div>
        <Input placeholder="Empresa (opcional)" {...form.register("company")} />
      </div>
      <div className="grid gap-4 md:grid-cols-2">
        <div>
          <select className={selectCls} {...form.register("projectType")}>
            <option value="">Tipo de proyecto *</option>
            {projectTypes.map((p) => <option key={p.value} value={p.value}>{p.label}</option>)}
          </select>
          {err.projectType && <p className="mt-1 text-xs text-destructive">{err.projectType.message}</p>}
        </div>
        <Input placeholder="Presupuesto estimado (ej. $6,990 MXN)" list="budget-options" {...form.register("budget")} />
        <datalist id="budget-options">
          {budgets.map((b) => <option key={b} value={b} />)}
        </datalist>
      </div>
      <div className="grid gap-4 md:grid-cols-2">
        <select className={selectCls} {...form.register("timeline")}>
          <option value="">¿Para cuándo lo necesitas?</option>
          <option value="asap">Lo antes posible</option>
          <option value="1m">En 1 mes</option>
          <option value="1-3m">En 1 a 3 meses</option>
          <option value="3m+">Más de 3 meses</option>
          <option value="explorando">Solo estoy explorando</option>
        </select>
        <select className={selectCls} {...form.register("preferredContact")}>
          <option value="whatsapp">Prefiero contacto por WhatsApp</option>
          <option value="email">Prefiero contacto por correo</option>
          <option value="llamada">Prefiero una llamada</option>
        </select>
      </div>
      <div>
        <textarea
          placeholder="Cuéntanos tu proyecto: ¿qué necesitas, qué problema quieres resolver, tienes referencias? *"
          rows={5}
          className="flex w-full rounded-md border border-input bg-background px-3 py-2 text-sm shadow-xs placeholder:text-muted-foreground focus-visible:outline-none focus-visible:ring-1 focus-visible:ring-ring"
          {...form.register("message")}
        />
        {err.message && <p className="mt-1 text-xs text-destructive">{err.message.message}</p>}
      </div>
      <label className="flex items-center gap-2 text-sm text-muted-foreground">
        <input type="checkbox" className="h-4 w-4 rounded border-input" {...form.register("meetingRequested")} />
        Quiero agendar una reunión para revisar mi proyecto
      </label>
      <div>
        <label className="flex items-start gap-2 text-sm text-muted-foreground">
          <input type="checkbox" className="mt-0.5 h-4 w-4 rounded border-input" {...form.register("privacy")} />
          <span>
            He leído y acepto el <a href="/privacidad" className="text-[var(--brand-cyan)] underline" target="_blank" rel="noreferrer">aviso de privacidad</a>.
          </span>
        </label>
        {form.formState.errors.privacy && <p className="mt-1 text-xs text-destructive">{form.formState.errors.privacy.message}</p>}
      </div>
      <Button type="submit" disabled={pending} className="w-full">
        {pending ? "Enviando..." : "Solicitar cotización"}
      </Button>
      <p className="text-xs text-muted-foreground">Al enviar aceptas que te contactemos para dar seguimiento a tu solicitud. Consulta nuestro <a href="/privacidad" className="underline hover:text-foreground">Aviso de privacidad</a>.</p>
    </form>
  );
}
