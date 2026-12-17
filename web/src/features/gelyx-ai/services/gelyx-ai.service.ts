import type { Agent, Channel, ChatReply, ConversationDetail, ConversationSummary, KnowledgeDocument, Paged } from "../types/gelyx-ai.types";

async function request<T>(path: string, init?: RequestInit): Promise<T> {
  const response = await fetch(`/api/gelyx-ai/${path}`, {
    ...init,
    headers: { ...(init?.body ? { "Content-Type": "application/json" } : {}), ...init?.headers },
  });
  if (!response.ok) {
    const body = (await response.json().catch(() => null)) as { code?: string } | null;
    throw new Error(body?.code ?? "request_failed");
  }
  return (await response.json()) as T;
}

export const gelyxAiService = {
  getAgents: () => request<Agent[]>("agents"),
  updateAgent: (key: string, input: { systemPrompt: string; model: string | null; temperature: number | null; maxToolIterations: number; tools: string[] }) =>
    request<Agent>(`agents/${encodeURIComponent(key)}`, { method: "PUT", body: JSON.stringify(input) }),
  chat: (input: { agentKey: string; conversationId: string | null; message: string }) =>
    request<ChatReply>("chat", { method: "POST", body: JSON.stringify(input) }),
  getConversations: (page = 1, pageSize = 20) => request<Paged<ConversationSummary>>(`conversations?page=${page}&pageSize=${pageSize}`),
  getConversation: (id: string) => request<ConversationDetail>(`conversations/${id}`),
  getKnowledge: () => request<KnowledgeDocument[]>("knowledge"),
  createKnowledge: (input: { title: string; content: string }) =>
    request<KnowledgeDocument>("knowledge", { method: "POST", body: JSON.stringify(input) }),
  archiveKnowledge: (id: string) => request<KnowledgeDocument>(`knowledge/${id}/archive`, { method: "POST" }),
  getChannels: () => request<Channel[]>("channels"),
};
