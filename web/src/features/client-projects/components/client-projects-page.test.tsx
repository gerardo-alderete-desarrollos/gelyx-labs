import { fireEvent, render, screen, waitFor } from "@testing-library/react";
import { describe, expect, it, vi } from "vitest";
import { ClientProjectsPage } from "./client-projects-page";

vi.mock("@/features/auth/hooks/use-session", () => ({
  useSession: () => ({ data: { permissions: ["client-projects.update"] } }),
}));
vi.mock("@/lib/notify", () => ({ notify: { success: vi.fn(), error: vi.fn(), info: vi.fn() } }));
vi.mock("./final-quote-panel", () => ({ FinalQuotePanel: () => null }));
vi.mock("./nps-panel", () => ({ NpsPanel: () => null }));

const summary = { id: "p1", name: "Proyecto Uno", status: "quoted", supportPlanName: null, createdAt: "2026-12-01T00:00:00Z", requiredTotal: 2, requiredDone: 0, intakeStatus: "pending" };
const project = { id: "p1", name: "Proyecto Uno", status: "quoted", supportPlanName: null, createdAt: "2026-12-01T00:00:00Z", intake: null };

function json(body: unknown, status = 200) {
  return new Response(JSON.stringify(body), { status });
}

function stubFetch(access: { email: string | null; accountExists: boolean; hasPortalRole: boolean }) {
  const fetchMock = vi.fn(async (input: RequestInfo | URL) => {
    const url = String(input);
    if (url.startsWith("/api/leads")) return json({ items: [], total: 0 });
    if (url.startsWith("/api/client-projects?")) return json({ items: [summary], total: 1 });
    if (url === "/api/client-projects/p1") return json(project);
    if (url === "/api/portal/access/p1") return json(access);
    if (url === "/api/portal/invite/p1") return json({ email: "ana@example.com", userCreated: true });
    return json({}, 404);
  });
  vi.stubGlobal("fetch", fetchMock);
  return fetchMock;
}

describe("ClientProjectsPage portal access", () => {
  it("shows that the client already has an account and hides the invite button", async () => {
    stubFetch({ email: "ana@example.com", accountExists: true, hasPortalRole: true });
    render(<ClientProjectsPage />);

    fireEvent.click(await screen.findByRole("button", { name: "Ver" }, { timeout: 10000 }));

    expect(await screen.findByText("El cliente ya tiene cuenta del portal (ana@example.com).", undefined, { timeout: 10000 })).toBeInTheDocument();
    expect(screen.queryByRole("button", { name: "Crear acceso del cliente" })).toBeNull();
    vi.unstubAllGlobals();
  });

  it("shows the invite button when the account has no portal role yet", async () => {
    stubFetch({ email: "ana@example.com", accountExists: true, hasPortalRole: false });
    render(<ClientProjectsPage />);

    fireEvent.click(await screen.findByRole("button", { name: "Ver" }, { timeout: 10000 }));

    const invite = await screen.findByRole("button", { name: "Crear acceso del cliente" }, { timeout: 10000 });
    fireEvent.click(invite);

    await waitFor(() => expect(screen.getByText("El cliente ya tiene cuenta del portal (ana@example.com).")).toBeInTheDocument());
    expect(screen.queryByRole("button", { name: "Crear acceso del cliente" })).toBeNull();
    vi.unstubAllGlobals();
  });
});
