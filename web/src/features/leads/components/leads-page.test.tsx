import { fireEvent, render, screen, waitFor } from "@testing-library/react";
import { beforeEach, describe, expect, it, vi } from "vitest";
import { LeadsPage } from "./leads-page";

const bookingUrl = "https://gelyxs-labs.vercel.app/agendar/tok-123";

const baseLead = {
  id: "11111111-1111-4111-8111-111111111111",
  name: "Gerardo Alderete Flores",
  email: "gerardoalderete92@gmail.com",
  phone: "5562300984",
  message: "Quiero una landing",
  status: "responded",
  source: "gelyx-ai",
  respondedAt: "2026-12-23T22:41:35Z",
  responseChannel: "whatsapp",
  responseSubject: "Cotización GELYX Labs - desarrollo",
  responseBody: "Hola Gerardo,\n\nElige el día y la hora aquí: " + bookingUrl,
  createdAt: "2026-12-23T22:30:20Z",
};

let lead: Omit<typeof baseLead, "respondedAt" | "responseChannel"> & { respondedAt?: string | null; responseChannel?: string | null } = baseLead;

describe("LeadsPage", () => {
  beforeEach(() => {
    lead = baseLead;
    vi.restoreAllMocks();
    vi.spyOn(window, "confirm").mockReturnValue(true);
    vi.stubGlobal("fetch", vi.fn(async (url: string, init?: RequestInit) => {
      if (init?.method === "POST" && url.endsWith("/booking-link")) {
        return {
          ok: true,
          json: async () => ({
            bookingUrl,
            subject: "Agenda tu reunión con GELYX Labs",
            bodyText: `Elige el día y la hora aquí: ${bookingUrl}`,
            emailSent: true,
            whatsAppSent: true,
          }),
        };
      }
      if (url.includes("/activities")) return { ok: true, json: async () => [] };
      if (url.includes("/response-template")) {
        return { ok: true, json: async () => ({ subject: "Reunión GELYX Labs", bodyText: `Agenda aquí: ${bookingUrl}`, bookingUrl }) };
      }
      return { ok: true, json: async () => ({ items: [lead], total: 1 }) };
    }));
  });

  it("sends the booking link by email and WhatsApp even when the lead was already answered", async () => {
    render(<LeadsPage />);
    fireEvent.click(await screen.findByRole("button", { name: "Ver" }));

    fireEvent.click(screen.getByRole("button", { name: "Enviar enlace (correo + WhatsApp)" }));

    expect(await screen.findByText("Enlace enviado por correo + WhatsApp")).toBeInTheDocument();
    expect(screen.getByRole("link", { name: bookingUrl })).toHaveAttribute("href", bookingUrl);
    expect(fetch).toHaveBeenCalledWith(`/api/leads/${lead.id}/booking-link`, expect.objectContaining({ method: "POST" }));
  });

  it("loads the server response template with the booking URL instead of the placeholder", async () => {
    lead = { ...baseLead, status: "new", respondedAt: null, responseChannel: null };
    render(<LeadsPage />);
    fireEvent.click(await screen.findByRole("button", { name: "Ver" }));

    await waitFor(() => {
      expect(screen.getByDisplayValue("Reunión GELYX Labs")).toBeInTheDocument();
    });
    expect(screen.getByDisplayValue(`Agenda aquí: ${bookingUrl}`)).toBeInTheDocument();
  });
});
