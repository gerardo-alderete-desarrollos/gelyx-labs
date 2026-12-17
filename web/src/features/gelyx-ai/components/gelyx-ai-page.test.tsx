import { fireEvent, render, screen } from "@testing-library/react";
import { describe, expect, it, vi } from "vitest";
import { GelyxAiPage } from "./gelyx-ai-page";

vi.mock("../services/gelyx-ai.service", () => ({
  gelyxAiService: {
    getAgents: vi.fn().mockResolvedValue([{
      id: "a1", key: "commercial", name: "Agente comercial", systemPrompt: "prompt", model: null,
      temperature: null, maxToolIterations: 5, isActive: true, tools: ["get_service_catalog"], updatedAt: "2026-12-17T00:00:00Z",
    }]),
    getConversations: vi.fn().mockResolvedValue({ items: [], total: 0, page: 1, pageSize: 20 }),
    getKnowledge: vi.fn().mockResolvedValue([]),
    getChannels: vi.fn().mockResolvedValue([{ kind: "web", displayName: "Chat web", status: "connected", configured: true, externalId: null }]),
    getMetrics: vi.fn().mockResolvedValue({ conversations: 3, messages: 10, toolExecutions: 2, inputTokens: 100, outputTokens: 50, estimatedCostUsd: 0.001, byDay: [] }),
    getFollowUps: vi.fn().mockResolvedValue([{
      id: "t1", title: "Llamar a Ana", notes: null, leadId: null, status: "open",
      dueAt: null, createdAt: "2026-12-17T00:00:00Z", completedAt: null,
    }]),
    updateAgent: vi.fn(),
    chat: vi.fn(),
    createFollowUp: vi.fn(),
    completeFollowUp: vi.fn(),
  },
}));
vi.mock("@/lib/notify", () => ({ notify: { success: vi.fn(), error: vi.fn(), info: vi.fn() } }));

describe("GelyxAiPage", () => {
  it("shows the AI usage metrics and the channel status", async () => {
    render(<GelyxAiPage />);

    expect(await screen.findByText("Tokens entrada")).toBeInTheDocument();
    expect(screen.getByText("100")).toBeInTheDocument();
    expect(screen.getByText("Chat web")).toBeInTheDocument();
  });

  it("lists pending follow-ups and completes them", async () => {
    render(<GelyxAiPage />);
    await screen.findByText("Tokens entrada");

    fireEvent.click(screen.getByRole("tab", { name: "Seguimientos" }));
    expect(await screen.findByText("Llamar a Ana")).toBeInTheDocument();
    fireEvent.click(screen.getByRole("button", { name: "Completar" }));

    const { gelyxAiService } = await import("../services/gelyx-ai.service");
    expect(gelyxAiService.completeFollowUp).toHaveBeenCalledWith("t1");
  });
});
