import { fireEvent, render, screen, waitFor } from "@testing-library/react";
import { describe, expect, it, vi } from "vitest";
import { GelyxAiChatWidget } from "./chat-widget";

const refresh = vi.hoisted(() => vi.fn());
vi.mock("next/navigation", () => ({ useRouter: () => ({ refresh }) }));

function sseResponse(frames: string[]): Response {
  const stream = new ReadableStream({
    start(controller) {
      for (const frame of frames) controller.enqueue(new TextEncoder().encode(frame));
      controller.close();
    },
  });
  return new Response(stream, { status: 200, headers: { "Content-Type": "text/event-stream" } });
}

describe("GelyxAiChatWidget", () => {
  it("opens the chat and renders the streamed reply", async () => {
    const fetchMock = vi.fn().mockResolvedValue(sseResponse([
      'event: conversation\ndata: {"token":"chat-token"}\n\n',
      'event: delta\ndata: {"text":"Hola "}\n\n',
      'event: delta\ndata: {"text":"desde Gelyx AI"}\n\n',
      'event: done\ndata: {"reply":"Hola desde Gelyx AI","toolsUsed":[]}\n\n',
    ]));
    vi.stubGlobal("fetch", fetchMock);
    render(<GelyxAiChatWidget />);

    fireEvent.click(screen.getByRole("button", { name: "Abrir el chat" }));
    fireEvent.change(screen.getByLabelText("Escribe tu mensaje…"), { target: { value: "Hola" } });
    fireEvent.click(screen.getByRole("button", { name: "Enviar" }));

    expect(await screen.findByText("Hola desde Gelyx AI")).toBeInTheDocument();
    expect(sessionStorage.getItem("gelyx-ai-chat-token")).toBe("chat-token");
    expect(fetchMock).toHaveBeenCalledWith("/api/public/gelyx-ai/chat", expect.objectContaining({ method: "POST" }));
    vi.unstubAllGlobals();
  });

  it("switches the widget language with the language selector", async () => {
    render(<GelyxAiChatWidget />);
    fireEvent.click(screen.getByRole("button", { name: "Abrir el chat" }));

    fireEvent.change(screen.getByLabelText("Idioma"), { target: { value: "en" } });

    expect(document.cookie).toContain("NEXT_LOCALE=en");
    await waitFor(() => expect(refresh).toHaveBeenCalled());
  });

  it("shows a rate limit message when the provider is saturated", async () => {
    vi.stubGlobal("fetch", vi.fn().mockResolvedValue(sseResponse([
      'event: conversation\ndata: {"token":"chat-token"}\n\n',
      'event: error\ndata: {"code":"ai_provider_rate_limited"}\n\n',
    ])));
    render(<GelyxAiChatWidget />);

    fireEvent.click(screen.getByRole("button", { name: "Abrir el chat" }));
    fireEvent.change(screen.getByLabelText("Escribe tu mensaje…"), { target: { value: "Hola" } });
    fireEvent.click(screen.getByRole("button", { name: "Enviar" }));

    expect(await screen.findByRole("alert")).toHaveTextContent("El asistente está saturado ahora mismo.");
    vi.unstubAllGlobals();
  });
});
