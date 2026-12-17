"use client";

import { useEffect, useState } from "react";
import { useTranslations } from "next-intl";
import { Button } from "@/components/ui/button";
import { Input } from "@/components/ui/input";
import { notify } from "@/lib/notify";
import { gelyxAiService } from "../services/gelyx-ai.service";
import type { Agent, AiMetrics, Channel, ConversationDetail, ConversationSummary, FollowUpTask, KnowledgeDocument } from "../types/gelyx-ai.types";

const KNOWN_TOOLS = ["get_service_catalog"];
const TABS = ["agents", "conversations", "knowledge", "followUps", "playground"] as const;
type Tab = (typeof TABS)[number];
type AgentDraft = { systemPrompt: string; model: string; temperature: string; maxToolIterations: string; tools: string[] };
type PlaygroundMessage = { role: "user" | "assistant"; content: string; tools?: string[]; pending?: { executionId: string; toolKey: string }[] };

export function GelyxAiPage() {
  const t = useTranslations("gelyxAi");
  const [tab, setTab] = useState<Tab>("agents");
  const [agents, setAgents] = useState<Agent[]>([]);
  const [drafts, setDrafts] = useState<Record<string, AgentDraft>>({});
  const [saving, setSaving] = useState<string | null>(null);
  const [conversations, setConversations] = useState<ConversationSummary[]>([]);
  const [selectedConversation, setSelectedConversation] = useState<ConversationDetail | null>(null);
  const [knowledge, setKnowledge] = useState<KnowledgeDocument[]>([]);
  const [channels, setChannels] = useState<Channel[]>([]);
  const [metrics, setMetrics] = useState<AiMetrics | null>(null);
  const [followUps, setFollowUps] = useState<FollowUpTask[]>([]);
  const [followUpTitle, setFollowUpTitle] = useState("");
  const [followUpDue, setFollowUpDue] = useState("");
  const [followUpBusy, setFollowUpBusy] = useState(false);
  const [allowWriteActions, setAllowWriteActions] = useState(false);
  const [knowledgeTitle, setKnowledgeTitle] = useState("");
  const [knowledgeContent, setKnowledgeContent] = useState("");
  const [knowledgeBusy, setKnowledgeBusy] = useState(false);
  const [playgroundAgent, setPlaygroundAgent] = useState("");
  const [playgroundConversation, setPlaygroundConversation] = useState<string | null>(null);
  const [playgroundMessages, setPlaygroundMessages] = useState<PlaygroundMessage[]>([]);
  const [playgroundInput, setPlaygroundInput] = useState("");
  const [playgroundSending, setPlaygroundSending] = useState(false);

  function toDraft(agent: Agent): AgentDraft {
    return {
      systemPrompt: agent.systemPrompt,
      model: agent.model ?? "",
      temperature: agent.temperature === null ? "" : String(agent.temperature),
      maxToolIterations: String(agent.maxToolIterations),
      tools: agent.tools,
    };
  }

  useEffect(() => {
    let cancelled = false;
    (async () => {
      try {
        const [agentList, conversationList, knowledgeList, channelList, metricsData, followUpList] = await Promise.all([
          gelyxAiService.getAgents(),
          gelyxAiService.getConversations(),
          gelyxAiService.getKnowledge(),
          gelyxAiService.getChannels(),
          gelyxAiService.getMetrics(),
          gelyxAiService.getFollowUps(),
        ]);
        if (cancelled) return;
        setAgents(agentList);
        setDrafts(Object.fromEntries(agentList.map((agent) => [agent.key, toDraft(agent)])));
        setPlaygroundAgent(agentList[0]?.key ?? "");
        setConversations(conversationList.items);
        setKnowledge(knowledgeList);
        setChannels(channelList);
        setMetrics(metricsData);
        setFollowUps(followUpList);
      } catch {
        if (!cancelled) notify.error(t("loadError"));
      }
    })();
    return () => { cancelled = true; };
  }, [t]);

  async function saveAgent(agent: Agent) {
    const draft = drafts[agent.key];
    if (!draft) return;
    setSaving(agent.key);
    try {
      const updated = await gelyxAiService.updateAgent(agent.key, {
        systemPrompt: draft.systemPrompt,
        model: draft.model.trim() || null,
        temperature: draft.temperature.trim() === "" ? null : Number(draft.temperature),
        maxToolIterations: Number(draft.maxToolIterations) || 1,
        tools: draft.tools,
      });
      setAgents((prev) => prev.map((item) => (item.key === updated.key ? updated : item)));
      setDrafts((prev) => ({ ...prev, [updated.key]: toDraft(updated) }));
      notify.success(t("agentSaved"));
    } catch {
      notify.error(t("saveError"));
    } finally {
      setSaving(null);
    }
  }

  function toggleTool(agentKey: string, tool: string) {
    setDrafts((prev) => {
      const draft = prev[agentKey];
      if (!draft) return prev;
      const tools = draft.tools.includes(tool) ? draft.tools.filter((item) => item !== tool) : [...draft.tools, tool];
      return { ...prev, [agentKey]: { ...draft, tools } };
    });
  }

  async function openConversation(id: string) {
    try {
      setSelectedConversation(await gelyxAiService.getConversation(id));
    } catch {
      notify.error(t("loadError"));
    }
  }

  async function addKnowledge() {
    if (!knowledgeTitle.trim() || !knowledgeContent.trim()) return;
    setKnowledgeBusy(true);
    try {
      const document = await gelyxAiService.createKnowledge({ title: knowledgeTitle, content: knowledgeContent });
      setKnowledge((prev) => [document, ...prev]);
      setKnowledgeTitle("");
      setKnowledgeContent("");
      notify.success(t("knowledgeSaved"));
    } catch {
      notify.error(t("saveError"));
    } finally {
      setKnowledgeBusy(false);
    }
  }

  async function archiveKnowledge(document: KnowledgeDocument) {
    setKnowledgeBusy(true);
    try {
      const updated = await gelyxAiService.archiveKnowledge(document.id);
      setKnowledge((prev) => prev.map((item) => (item.id === updated.id ? updated : item)));
    } catch {
      notify.error(t("saveError"));
    } finally {
      setKnowledgeBusy(false);
    }
  }

  async function addFollowUp() {
    if (!followUpTitle.trim()) return;
    setFollowUpBusy(true);
    try {
      const task = await gelyxAiService.createFollowUp({
        title: followUpTitle,
        notes: null,
        leadId: null,
        dueAt: followUpDue ? new Date(`${followUpDue}T12:00:00Z`).toISOString() : null,
      });
      setFollowUps((prev) => [task, ...prev]);
      setFollowUpTitle("");
      setFollowUpDue("");
    } catch {
      notify.error(t("saveError"));
    } finally {
      setFollowUpBusy(false);
    }
  }

  async function completeFollowUp(task: FollowUpTask) {
    setFollowUpBusy(true);
    try {
      await gelyxAiService.completeFollowUp(task.id);
      setFollowUps((prev) => prev.filter((item) => item.id !== task.id));
    } catch {
      notify.error(t("saveError"));
    } finally {
      setFollowUpBusy(false);
    }
  }

  async function sendPlayground() {
    const message = playgroundInput.trim();
    if (!message || !playgroundAgent) return;
    await runPlayground(message);
  }

  async function confirmPendingAction(executionId: string) {
    await runPlayground(t("confirmPendingMessage"), [executionId]);
  }

  async function runPlayground(message: string, confirmedExecutionIds?: string[]) {
    setPlaygroundSending(true);
    setPlaygroundMessages((prev) => [...prev, { role: "user", content: message }]);
    setPlaygroundInput("");
    try {
      const reply = await gelyxAiService.chat({
        agentKey: playgroundAgent,
        conversationId: playgroundConversation,
        message,
        allowWriteActions,
        confirmedExecutionIds,
      });
      setPlaygroundConversation(reply.conversationId);
      setPlaygroundMessages((prev) => [...prev, {
        role: "assistant",
        content: reply.reply,
        tools: reply.toolsUsed,
        pending: reply.pendingActions?.map((action) => ({ executionId: action.executionId, toolKey: action.toolKey })),
      }]);
    } catch (error) {
      const message = (error as Error).message === "ai_provider_rate_limited" ? t("chatRateLimited") : t("chatError");
      setPlaygroundMessages((prev) => [...prev, { role: "assistant", content: message }]);
    } finally {
      setPlaygroundSending(false);
    }
  }

  return (
    <div className="space-y-6">
      <div>
        <h1 className="font-heading text-2xl font-bold">{t("title")}</h1>
        <p className="text-sm text-muted-foreground">{t("description")}</p>
      </div>

      {channels.length > 0 && (
        <section aria-label={t("channelsTitle")} className="flex flex-wrap gap-2">
          {channels.map((channel) => (
            <span key={channel.kind} className="flex items-center gap-2 rounded-full border border-border px-3 py-1 text-xs">
              <span className={`size-2 rounded-full ${channel.configured && channel.status === "connected" ? "bg-emerald-500" : "bg-amber-500"}`} aria-hidden="true" />
              <span className="font-medium">{channel.displayName}</span>
              <span className="text-muted-foreground">
                {channel.configured ? channel.status : t("channelNotConfigured")}
              </span>
            </span>
          ))}
        </section>
      )}

      {metrics && (
        <section aria-label={t("metricsTitle")} className="grid gap-2 text-sm sm:grid-cols-3 lg:grid-cols-6">
          {([
            ["metricsConversations", metrics.conversations],
            ["metricsMessages", metrics.messages],
            ["metricsTools", metrics.toolExecutions],
            ["metricsInputTokens", metrics.inputTokens],
            ["metricsOutputTokens", metrics.outputTokens],
          ] as const).map(([key, value]) => (
            <div key={key} className="rounded-xl border border-border bg-card px-3 py-2">
              <p className="text-xs text-muted-foreground">{t(key)}</p>
              <p className="font-heading text-lg font-semibold">{value.toLocaleString("es-MX")}</p>
            </div>
          ))}
          <div className="rounded-xl border border-border bg-card px-3 py-2">
            <p className="text-xs text-muted-foreground">{t("metricsCost")}</p>
            <p className="font-heading text-lg font-semibold">${metrics.estimatedCostUsd.toFixed(4)} USD</p>
          </div>
        </section>
      )}

      <div className="flex flex-wrap gap-2" role="tablist">
        {TABS.map((item) => (
          <button key={item} type="button" role="tab" aria-selected={tab === item} onClick={() => setTab(item)}
            className={`rounded-full border px-4 py-1.5 text-sm ${tab === item ? "border-[var(--brand-cyan)] bg-[var(--brand-cyan)]/10 font-medium" : "border-border text-muted-foreground hover:bg-muted"}`}>
            {t(`tabs.${item}`)}
          </button>
        ))}
      </div>

      {tab === "agents" && (
        <div className="space-y-4">
          {agents.map((agent) => {
            const draft = drafts[agent.key];
            if (!draft) return null;
            return (
              <section key={agent.key} className="rounded-2xl border border-border bg-card p-5">
                <div className="flex flex-wrap items-center justify-between gap-2">
                  <h2 className="font-heading text-lg font-semibold">{agent.name}</h2>
                  <span className="rounded-full bg-muted px-2 py-0.5 text-xs">{agent.key}</span>
                </div>
                <label className="mt-3 block text-sm">
                  <span className="mb-1 block text-muted-foreground">{t("prompt")}</span>
                  <textarea aria-label={`${agent.key}-prompt`} rows={5} className="w-full rounded-md border border-input bg-background px-3 py-2 text-sm"
                    value={draft.systemPrompt} onChange={(e) => setDrafts((prev) => ({ ...prev, [agent.key]: { ...draft, systemPrompt: e.target.value } }))} />
                </label>
                <div className="mt-3 grid gap-3 sm:grid-cols-3">
                  <label className="text-sm"><span className="mb-1 block text-muted-foreground">{t("model")}</span>
                    <Input value={draft.model} placeholder={t("modelPlaceholder")} onChange={(e) => setDrafts((prev) => ({ ...prev, [agent.key]: { ...draft, model: e.target.value } }))} /></label>
                  <label className="text-sm"><span className="mb-1 block text-muted-foreground">{t("temperature")}</span>
                    <Input type="number" min={0} max={2} step="0.1" value={draft.temperature} onChange={(e) => setDrafts((prev) => ({ ...prev, [agent.key]: { ...draft, temperature: e.target.value } }))} /></label>
                  <label className="text-sm"><span className="mb-1 block text-muted-foreground">{t("maxIterations")}</span>
                    <Input type="number" min={1} max={10} value={draft.maxToolIterations} onChange={(e) => setDrafts((prev) => ({ ...prev, [agent.key]: { ...draft, maxToolIterations: e.target.value } }))} /></label>
                </div>
                <fieldset className="mt-3">
                  <legend className="text-sm text-muted-foreground">{t("tools")}</legend>
                  <div className="mt-1 flex flex-wrap gap-3">
                    {KNOWN_TOOLS.map((tool) => (
                      <label key={tool} className="flex items-center gap-2 text-sm">
                        <input type="checkbox" className="h-4 w-4 rounded border-input" checked={draft.tools.includes(tool)} onChange={() => toggleTool(agent.key, tool)} />
                        {tool}
                      </label>
                    ))}
                  </div>
                </fieldset>
                <div className="mt-4 flex justify-end">
                  <Button size="sm" onClick={() => saveAgent(agent)} disabled={saving === agent.key}>{saving === agent.key ? t("saving") : t("save")}</Button>
                </div>
              </section>
            );
          })}
          {agents.length === 0 && <p className="text-sm text-muted-foreground">{t("noAgents")}</p>}
        </div>
      )}

      {tab === "conversations" && (
        <div className="grid gap-4 md:grid-cols-2">
          <section className="rounded-2xl border border-border bg-card p-4">
            <ul className="divide-y divide-border">
              {conversations.map((conversation) => (
                <li key={conversation.id}>
                  <button type="button" onClick={() => openConversation(conversation.id)}
                    className={`flex w-full flex-wrap items-center justify-between gap-2 py-2 text-left text-sm hover:bg-muted/50 ${selectedConversation?.id === conversation.id ? "font-medium" : ""}`}>
                    <span className="min-w-0">
                      <span className="block truncate">{conversation.leadName ?? conversation.agentKey} · {conversation.channel}</span>
                      <span className="block text-xs text-muted-foreground">{new Date(conversation.lastMessageAt).toLocaleString("es-MX")}</span>
                    </span>
                    <span className="rounded-full bg-muted px-2 py-0.5 text-xs">{conversation.status}</span>
                  </button>
                </li>
              ))}
              {conversations.length === 0 && <li className="py-4 text-sm text-muted-foreground">{t("noConversations")}</li>}
            </ul>
          </section>
          <section className="rounded-2xl border border-border bg-card p-4">
            {selectedConversation ? (
              <>
                <div className="flex items-center justify-between gap-2">
                  <h2 className="font-heading text-sm font-semibold">{selectedConversation.agentKey} · {selectedConversation.channel}</h2>
                  <Button size="sm" variant="ghost" onClick={() => setSelectedConversation(null)}>{t("close")}</Button>
                </div>
                <ol className="mt-3 space-y-2 text-sm">
                  {selectedConversation.messages.map((message) => (
                    <li key={message.id} className={`rounded-lg px-3 py-2 ${message.role === "assistant" ? "bg-muted/60" : "border border-border/60"}`}>
                      <p className="text-xs font-medium text-muted-foreground">{message.role}{message.toolName ? ` · ${message.toolName}` : ""} · {new Date(message.createdAt).toLocaleString("es-MX")}</p>
                      <p className="mt-1 whitespace-pre-wrap break-words">{message.content}</p>
                    </li>
                  ))}
                </ol>
              </>
            ) : <p className="text-sm text-muted-foreground">{t("selectConversation")}</p>}
          </section>
        </div>
      )}

      {tab === "knowledge" && (
        <div className="grid gap-4 md:grid-cols-2">
          <section className="rounded-2xl border border-border bg-card p-4">
            <h2 className="font-heading text-sm font-semibold">{t("knowledgeTitle")}</h2>
            <ul className="mt-2 divide-y divide-border text-sm">
              {knowledge.map((document) => (
                <li key={document.id} className="flex flex-wrap items-center justify-between gap-2 py-2">
                  <span className="min-w-0">
                    <span className="block truncate font-medium">{document.title}</span>
                    <span className="text-xs text-muted-foreground">{document.status} · {t("chunks", { count: document.chunks })}</span>
                  </span>
                  {document.status !== "archived" && (
                    <Button size="sm" variant="ghost" onClick={() => archiveKnowledge(document)} disabled={knowledgeBusy}>{t("archive")}</Button>
                  )}
                </li>
              ))}
              {knowledge.length === 0 && <li className="py-3 text-muted-foreground">{t("noKnowledge")}</li>}
            </ul>
          </section>
          <section className="space-y-3 rounded-2xl border border-border bg-card p-4">
            <h2 className="font-heading text-sm font-semibold">{t("addKnowledge")}</h2>
            <Input placeholder={t("knowledgeName")} value={knowledgeTitle} onChange={(e) => setKnowledgeTitle(e.target.value)} />
            <textarea aria-label={t("knowledgeContent")} rows={8} placeholder={t("knowledgeContent")}
              className="w-full rounded-md border border-input bg-background px-3 py-2 text-sm"
              value={knowledgeContent} onChange={(e) => setKnowledgeContent(e.target.value)} />
            <div className="flex justify-end">
              <Button size="sm" onClick={addKnowledge} disabled={knowledgeBusy || !knowledgeTitle.trim() || !knowledgeContent.trim()}>{knowledgeBusy ? t("saving") : t("add")}</Button>
            </div>
          </section>
        </div>
      )}

      {tab === "followUps" && (
        <section className="rounded-2xl border border-border bg-card p-4">
          <h2 className="font-heading text-sm font-semibold">{t("followUpsTitle")}</h2>
          <div className="mt-3 flex flex-wrap items-end gap-2">
            <label className="min-w-0 flex-1 text-sm">
              <span className="mb-1 block text-muted-foreground">{t("followUpName")}</span>
              <Input value={followUpTitle} onChange={(event) => setFollowUpTitle(event.target.value)} />
            </label>
            <label className="text-sm">
              <span className="mb-1 block text-muted-foreground">{t("followUpDue")}</span>
              <Input type="date" value={followUpDue} onChange={(event) => setFollowUpDue(event.target.value)} />
            </label>
            <Button size="sm" onClick={addFollowUp} disabled={followUpBusy || !followUpTitle.trim()}>{followUpBusy ? t("saving") : t("add")}</Button>
          </div>
          <ul className="mt-4 divide-y divide-border text-sm">
            {followUps.map((task) => (
              <li key={task.id} className="flex flex-wrap items-center justify-between gap-2 py-2">
                <span className="min-w-0">
                  <span className="block truncate font-medium">{task.title}</span>
                  <span className="text-xs text-muted-foreground">
                    {task.dueAt ? `${t("followUpDueLabel")}: ${new Date(task.dueAt).toLocaleDateString("es-MX")}` : t("followUpNoDue")}
                  </span>
                </span>
                <Button size="sm" variant="outline" onClick={() => completeFollowUp(task)} disabled={followUpBusy}>{t("followUpComplete")}</Button>
              </li>
            ))}
            {followUps.length === 0 && <li className="py-3 text-muted-foreground">{t("followUpsEmpty")}</li>}
          </ul>
        </section>
      )}

      {tab === "playground" && (
        <section className="rounded-2xl border border-border bg-card p-4">
          <div className="flex flex-wrap items-center justify-between gap-2">
            <label className="text-sm">
              <span className="mr-2 text-muted-foreground">{t("agent")}</span>
              <select className="rounded-md border border-input bg-background px-3 py-2 text-sm" value={playgroundAgent} onChange={(e) => { setPlaygroundAgent(e.target.value); setPlaygroundConversation(null); setPlaygroundMessages([]); }}>
                {agents.map((agent) => <option key={agent.key} value={agent.key}>{agent.name}</option>)}
              </select>
            </label>
            <div className="flex flex-wrap items-center gap-2">
              <label className="flex items-center gap-2 text-xs text-muted-foreground" title={t("allowWriteHint")}>
                <input type="checkbox" className="h-4 w-4 rounded border-input" checked={allowWriteActions} onChange={(event) => setAllowWriteActions(event.target.checked)} />
                {t("allowWrite")}
              </label>
              <Button size="sm" variant="outline" onClick={() => { setPlaygroundConversation(null); setPlaygroundMessages([]); }}>{t("newConversation")}</Button>
            </div>
          </div>
          <ol className="mt-3 max-h-96 space-y-2 overflow-y-auto text-sm">
            {playgroundMessages.map((message, index) => (
              <li key={index} className={`rounded-lg px-3 py-2 ${message.role === "assistant" ? "bg-muted/60" : "ml-auto max-w-[85%] border border-border/60"}`}>
                <p className="whitespace-pre-wrap break-words">{message.content}</p>
                {message.tools && message.tools.length > 0 && <p className="mt-1 text-xs text-muted-foreground">{t("toolsUsed")}: {message.tools.join(", ")}</p>}
                {message.pending?.map((action) => (
                  <div key={action.executionId} className="mt-2 flex flex-wrap items-center gap-2 rounded-lg border border-amber-300 bg-amber-50 px-2 py-1.5 text-xs text-amber-900">
                    <span>{t("pendingAction", { tool: action.toolKey })}</span>
                    <Button size="sm" onClick={() => confirmPendingAction(action.executionId)} disabled={playgroundSending}>{t("confirmAction")}</Button>
                  </div>
                ))}
              </li>
            ))}
            {playgroundMessages.length === 0 && <li className="text-muted-foreground">{t("playgroundHint")}</li>}
          </ol>
          <form className="mt-3 flex gap-2" onSubmit={(e) => { e.preventDefault(); void sendPlayground(); }}>
            <Input aria-label={t("message")} placeholder={t("message")} value={playgroundInput} onChange={(e) => setPlaygroundInput(e.target.value)} />
            <Button type="submit" disabled={playgroundSending || !playgroundInput.trim()}>{playgroundSending ? t("sending") : t("send")}</Button>
          </form>
        </section>
      )}
    </div>
  );
}
