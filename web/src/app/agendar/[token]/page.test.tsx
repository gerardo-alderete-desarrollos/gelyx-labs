import { fireEvent, render, screen } from "@testing-library/react";
import { describe, expect, it, vi } from "vitest";
import AgendarPage from "./page";

vi.mock("next/navigation", () => ({
  useParams: () => ({ token: "booking-token" }),
  useSearchParams: () => new URLSearchParams(),
}));

const invitation = {
  leadName: "Ana Prueba",
  leadEmail: "ana@example.com",
  leadPhone: "5512345678",
  meetingTypeKey: "diagnostico",
  meetingTypeName: "Diagnóstico",
  durationMinutes: 30,
  extensionMinutes: 0,
  isUsed: false,
  expiresAt: null,
  days: [{ date: "2026-12-20", slots: [{ startsAt: "2026-12-20T17:00:00Z", availableAdvisors: 1 }] }],
};

describe("AgendarPage", () => {
  it("preloads the lead name, email and phone in editable fields", async () => {
    vi.stubGlobal("fetch", vi.fn().mockResolvedValue(new Response(JSON.stringify(invitation), { status: 200 })));
    render(<AgendarPage />);

    fireEvent.click(await screen.findByRole("button", { name: /, 1 horarios disponibles/ }));
    fireEvent.click(screen.getByRole("button", { name: /hora de Ciudad de México/ }));

    expect(await screen.findByLabelText("Nombre completo")).toHaveValue("Ana Prueba");
    expect(screen.getByLabelText("Correo electrónico")).toHaveValue("ana@example.com");
    expect(screen.getByLabelText("Teléfono / WhatsApp (opcional)")).toHaveValue("5512345678");
    expect((screen.getByLabelText("Nombre completo") as HTMLInputElement).disabled).toBe(false);
    vi.unstubAllGlobals();
  });

  it("renders the calendar in English when the language is switched", async () => {
    vi.stubGlobal("fetch", vi.fn().mockResolvedValue(new Response(JSON.stringify(invitation), { status: 200 })));
    render(<AgendarPage />);

    fireEvent.click(await screen.findByRole("button", { name: "en" }));

    expect(screen.getByText("Schedule your meeting")).toBeInTheDocument();
    expect(screen.getByText("Highlighted days have available time slots.")).toBeInTheDocument();
    expect(screen.getByText("Pick a day")).toBeInTheDocument();
    expect(screen.getByRole("button", { name: /, 1 available time slots/ })).toBeInTheDocument();
    vi.unstubAllGlobals();
  });
});
