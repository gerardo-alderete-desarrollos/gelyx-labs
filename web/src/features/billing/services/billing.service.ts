import type { BillingProfile, CreateInvoiceInput, Invoice, InvoiceDetail } from "../types/billing.types";

async function request<T>(path: string, init?: RequestInit): Promise<T> {
  const response = await fetch(`/api/billing/${path}`, {
    ...init,
    headers: { ...(init?.body ? { "Content-Type": "application/json" } : {}), ...init?.headers },
  });
  if (!response.ok) {
    const body = (await response.json().catch(() => null)) as { code?: string } | null;
    throw new Error(body?.code ?? "request_failed");
  }
  return (await response.json()) as T;
}

export const billingService = {
  getInvoices: (projectId?: string) => request<Invoice[]>(`invoices${projectId ? `?projectId=${projectId}` : ""}`),
  getInvoice: (id: string) => request<InvoiceDetail>(`invoices/${id}`),
  createInvoice: (input: CreateInvoiceInput) => request<Invoice>("invoices", { method: "POST", body: JSON.stringify(input) }),
  cancelInvoice: (id: string, reason: string) =>
    request<Invoice>(`invoices/${id}/cancel`, { method: "POST", body: JSON.stringify({ reason }) }),
  getProfile: (leadId: string) => request<BillingProfile | null>(`profiles/${leadId}`),
};
