"use client";

import { useEffect, useState } from "react";
import { useForm } from "react-hook-form";
import { zodResolver } from "@hookform/resolvers/zod";
import { z } from "zod";
import { useTranslations } from "next-intl";
import { Button } from "@/components/ui/button";
import { Input } from "@/components/ui/input";
import { notify } from "@/lib/notify";

// Messages are catalog keys, translated at render time.
const schema = z.object({
  name: z.string().min(2, "nameRequired"),
  email: z.string().email("emailInvalid"),
  phone: z.string().min(8, "phoneRequired"),
  company: z.string().optional(),
  projectType: z.string().min(1, "projectTypeRequired"),
  service: z.string().optional(),
  budget: z.string().optional(),
  timeline: z.string().optional(),
  preferredContact: z.string().optional(),
  meetingRequested: z.boolean().optional(),
  privacy: z.boolean().refine((value) => value, "privacyRequired"),
  message: z.string().min(10, "messageMin"),
});

type FormValues = z.infer<typeof schema>;

const projectTypeKeys = ["landing", "web", "ecommerce", "sistema", "app", "otro"] as const;
const timelineKeys = ["asap", "1m", "1-3m", "3m+", "explorando"] as const;
const contactKeys = ["whatsapp", "email", "llamada"] as const;

type QuotePayload = {
  packageId?: string; packageName?: string; basePrice?: number;
  extras?: { id: string; label: string; price: number }[];
  scope?: string[];
  supportPlanId?: string; supportPlanName?: string; annualSupport?: boolean;
  subtotal?: number; currency?: string; generatedAt?: string;
};

export function QuoteForm() {
  const t = useTranslations("landing.quoteForm");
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
      notify.success(t("success"));
      form.reset({ name: "", email: "", phone: "", company: "", projectType: "", service: "", budget: "", timeline: "", preferredContact: "whatsapp", meetingRequested: false, privacy: false, message: "" });
    } catch {
      notify.error(t("error"));
    } finally {
      setPending(false);
    }
  }

  const err = form.formState.errors;
  const validation = (key: string) => t(`validation.${key}`);
  const selectCls = "flex h-9 w-full rounded-md border border-input bg-background px-3 py-1 text-sm shadow-xs focus-visible:outline-none focus-visible:ring-1 focus-visible:ring-ring";

  return (
    <form onSubmit={form.handleSubmit(onSubmit)} className="space-y-4 rounded-2xl border border-border bg-card p-6">
      <div className="grid gap-4 md:grid-cols-2">
        <div>
          <Input placeholder={t("placeholders.name")} {...form.register("name")} />
          {err.name && <p className="mt-1 text-xs text-destructive">{validation(err.name.message ?? "nameRequired")}</p>}
        </div>
        <div>
          <Input placeholder={t("placeholders.email")} type="email" {...form.register("email")} />
          {err.email && <p className="mt-1 text-xs text-destructive">{validation(err.email.message ?? "emailInvalid")}</p>}
        </div>
      </div>
      <div className="grid gap-4 md:grid-cols-2">
        <div>
          <Input placeholder={t("placeholders.phone")} {...form.register("phone")} />
          {err.phone && <p className="mt-1 text-xs text-destructive">{validation(err.phone.message ?? "phoneRequired")}</p>}
        </div>
        <Input placeholder={t("placeholders.company")} {...form.register("company")} />
      </div>
      <div className="grid gap-4 md:grid-cols-2">
        <div>
          <select className={selectCls} {...form.register("projectType")}>
            <option value="">{t("placeholders.projectType")}</option>
            {projectTypeKeys.map((key) => <option key={key} value={key}>{t(`projectTypes.${key}`)}</option>)}
          </select>
          {err.projectType && <p className="mt-1 text-xs text-destructive">{validation(err.projectType.message ?? "projectTypeRequired")}</p>}
        </div>
        <Input placeholder={t("placeholders.budget")} list="budget-options" {...form.register("budget")} />
        <datalist id="budget-options">
          {(t.raw("budgets") as string[]).map((budget) => <option key={budget} value={budget} />)}
        </datalist>
      </div>
      <div className="grid gap-4 md:grid-cols-2">
        <select className={selectCls} {...form.register("timeline")}>
          <option value="">{t("placeholders.timeline")}</option>
          {timelineKeys.map((key) => <option key={key} value={key}>{t(`timelines.${key}`)}</option>)}
        </select>
        <select className={selectCls} {...form.register("preferredContact")}>
          {contactKeys.map((key) => <option key={key} value={key}>{t(`contacts.${key}`)}</option>)}
        </select>
      </div>
      <div>
        <textarea
          placeholder={t("placeholders.message")}
          rows={5}
          className="flex w-full rounded-md border border-input bg-background px-3 py-2 text-sm shadow-xs placeholder:text-muted-foreground focus-visible:outline-none focus-visible:ring-1 focus-visible:ring-ring"
          {...form.register("message")}
        />
        {err.message && <p className="mt-1 text-xs text-destructive">{validation(err.message.message ?? "messageMin")}</p>}
      </div>
      <label className="flex items-center gap-2 text-sm text-muted-foreground">
        <input type="checkbox" className="h-4 w-4 rounded border-input" {...form.register("meetingRequested")} />
        {t("meeting")}
      </label>
      <div>
        <label className="flex items-start gap-2 text-sm text-muted-foreground">
          <input type="checkbox" className="mt-0.5 h-4 w-4 rounded border-input" {...form.register("privacy")} />
          <span>
            {t("privacyPrefix")}<a href="/privacidad" className="text-[var(--brand-cyan)] underline" target="_blank" rel="noreferrer">{t("privacyLink")}</a>{t("privacySuffix")}
          </span>
        </label>
        {form.formState.errors.privacy && <p className="mt-1 text-xs text-destructive">{validation(form.formState.errors.privacy.message ?? "privacyRequired")}</p>}
      </div>
      <Button type="submit" disabled={pending} className="w-full">
        {pending ? t("submitting") : t("submit")}
      </Button>
      <p className="text-xs text-muted-foreground">
        {t("disclaimerPrefix")}<a href="/privacidad" className="underline hover:text-foreground">{t("disclaimerLink")}</a>{t("disclaimerSuffix")}
      </p>
    </form>
  );
}
