export type Agent = {
  id: string;
  key: string;
  name: string;
  systemPrompt: string;
  model: string | null;
  temperature: number | null;
  maxToolIterations: number;
  isActive: boolean;
  tools: string[];
  updatedAt: string;
};

export type PendingToolAction = { executionId: string; toolKey: string; argumentsJson: string };

export type ChatReply = { conversationId: string; reply: string; toolsUsed: string[]; pendingActions?: PendingToolAction[] | null };

export type ConversationSummary = {
  id: string;
  agentKey: string;
  channel: string;
  status: string;
  leadName: string | null;
  summary: string | null;
  startedAt: string;
  lastMessageAt: string;
};

export type ConversationMessage = { id: string; role: string; content: string; toolName: string | null; createdAt: string };

export type ConversationDetail = {
  id: string;
  agentKey: string;
  channel: string;
  status: string;
  summary: string | null;
  messages: ConversationMessage[];
};

export type KnowledgeDocument = {
  id: string;
  title: string;
  source: string;
  status: string;
  version: number;
  chunks: number;
  updatedAt: string;
};

export type Paged<T> = { items: T[]; total: number; page: number; pageSize: number; pageCount?: number };

export type Channel = { kind: string; displayName: string; status: string; configured: boolean; externalId: string | null };

export type AiMetrics = {
  conversations: number;
  messages: number;
  toolExecutions: number;
  inputTokens: number;
  outputTokens: number;
  estimatedCostUsd: number;
  byDay: { date: string; requests: number; inputTokens: number; outputTokens: number }[];
};

export type FollowUpTask = {
  id: string;
  title: string;
  notes: string | null;
  leadId: string | null;
  status: string;
  dueAt: string | null;
  createdAt: string;
  completedAt: string | null;
};
