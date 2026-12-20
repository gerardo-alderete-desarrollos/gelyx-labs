"use client";

import { useEffect, useRef, useState } from "react";
import { useLocale, useTranslations } from "next-intl";
import { isAppLocale } from "@/i18n/routing";
import { MessageCircle, RotateCcw, Send, X } from "lucide-react";
import { Button } from "@/components/ui/button";
import { LocaleSwitcher } from "@/components/layout/locale-switcher";
import { ChatMarkdown } from "./chat-markdown";

type ChatMessage = { role: "user" | "assistant"; content: string };

const TOKEN_KEY = "gelyx-ai-chat-token";

/** Floating Gelyx AI commercial chat for visitors of the public site. */
export function GelyxAiChatWidget() {
  const t = useTranslations("gelyxAi.widget");
  const selectedLocale = useLocale();
  const language = isAppLocale(selectedLocale) ? selectedLocale : "es";
  const [open, setOpen] = useState(false);
  const [messages, setMessages] = useState<ChatMessage[]>([]);
  const [input, setInput] = useState("");
  const [sending, setSending] = useState(false);
  const [error, setError] = useState<string | null>(null);
  const listRef = useRef<HTMLOListElement | null>(null);

  useEffect(() => {
    const list = listRef.current;
    if (list && typeof list.scrollTo === "function") list.scrollTo({ top: list.scrollHeight });
  }, [messages, open]);

  // Restore the visitor history: only the conversation token is stored in the browser,
  // the messages live in the server (ai_messages) and are fetched by that token.
  useEffect(() => {
    let cancelled = false;
    (async () => {
      const token = localStorage.getItem(TOKEN_KEY);
      if (!token) return;
      try {
        const response = await fetch(`/api/public/gelyx-ai/chat/${encodeURIComponent(token)}`);
        if (!response.ok || cancelled) return;
        const history = (await response.json()) as { messages: { role: string; content: string }[] };
        if (cancelled) return;
        setMessages(history.messages.map((item) => ({ role: item.role === "assistant" ? "assistant" : "user", content: item.content })));
      } catch {
        // Keep the widget usable if the history cannot be loaded.
      }
    })();
    return () => { cancelled = true; };
  }, []);

  function updateAssistant(append: string) {
    setMessages((prev) => {
      const next = [...prev];
      for (let index = next.length - 1; index >= 0; index -= 1) {
        if (next[index].role === "assistant") {
          next[index] = { ...next[index], content: next[index].content + append };
          break;
        }
      }
      return next;
    });
  }

  function handleFrame(frame: string) {
    const lines = frame.split("\n");
    const eventName = lines.find((line) => line.startsWith("event: "))?.slice(7).trim();
    const rawData = lines.find((line) => line.startsWith("data: "))?.slice(6);
    if (!eventName || !rawData) return;
    const data = JSON.parse(rawData) as { token?: string; text?: string; code?: string };
    if (eventName === "conversation" && data.token) localStorage.setItem(TOKEN_KEY, data.token);
    else if (eventName === "delta" && data.text) updateAssistant(data.text);
    else if (eventName === "error") setError(data.code === "ai_provider_rate_limited" ? t("rateLimited") : t("error"));
  }

  async function send(event: React.FormEvent) {
    event.preventDefault();
    const message = input.trim();
    if (!message || sending) return;
    setInput("");
    setError(null);
    setSending(true);
    setMessages((prev) => [...prev, { role: "user", content: message }, { role: "assistant", content: "" }]);

    try {
      const response = await fetch("/api/public/gelyx-ai/chat", {
        method: "POST",
        headers: { "Content-Type": "application/json" },
        body: JSON.stringify({ token: localStorage.getItem(TOKEN_KEY), message, language }),
      });
      if (!response.ok || !response.body) {
        const body = (await response.json().catch(() => null)) as { code?: string } | null;
        setError(body?.code === "ai_provider_rate_limited" ? t("rateLimited") : t("error"));
        return;
      }
      const reader = response.body.getReader();
      const decoder = new TextDecoder();
      let buffer = "";
      while (true) {
        const { done, value } = await reader.read();
        if (done) break;
        buffer += decoder.decode(value, { stream: true });
        let boundary = buffer.indexOf("\n\n");
        while (boundary >= 0) {
          handleFrame(buffer.slice(0, boundary));
          buffer = buffer.slice(boundary + 2);
          boundary = buffer.indexOf("\n\n");
        }
      }
    } catch {
      setError(t("error"));
    } finally {
      setSending(false);
    }
  }

  return (
    <div className="fixed bottom-4 right-4 z-[var(--z-changes-bar)] flex flex-col items-end gap-2 print:hidden">
      {open && (
        <section className="flex h-[min(560px,calc(100vh-6rem))] w-[min(380px,calc(100vw-2rem))] flex-col overflow-hidden rounded-2xl border border-border bg-card shadow-2xl"
          aria-label={t("title")}>
          <header className="flex items-center justify-between gap-2 border-b border-border bg-muted/40 px-4 py-3">
            <div>
              <h2 className="font-heading text-sm font-semibold">{t("title")}</h2>
              <p className="text-xs text-muted-foreground">{t("subtitle")}</p>
            </div>
            <div className="flex items-center gap-1">
              <LocaleSwitcher compact />
              <button type="button" aria-label={t("newConversation")} title={t("newConversation")}
                onClick={() => { localStorage.removeItem(TOKEN_KEY); setMessages([]); setError(null); }}
                className="rounded-lg p-1.5 text-muted-foreground hover:bg-muted">
                <RotateCcw className="size-4" />
              </button>
              <button type="button" aria-label={t("close")} onClick={() => setOpen(false)} className="rounded-lg p-1.5 text-muted-foreground hover:bg-muted">
                <X className="size-4" />
              </button>
            </div>
          </header>

          <ol ref={listRef} className="flex-1 space-y-2 overflow-y-auto p-3 text-sm">
            <li className="rounded-lg bg-muted/50 px-3 py-2 text-muted-foreground">{t("welcome")}</li>
            {messages.map((message, index) => (
              <li key={index}
                className={message.role === "assistant" ? "rounded-lg bg-muted/50 px-3 py-2" : "ml-auto max-w-[85%] rounded-lg border border-border px-3 py-2"}>
                {message.role === "assistant" && message.content ? (
                  <ChatMarkdown content={message.content} />
                ) : (
                  <p className="whitespace-pre-wrap break-words">
                    {message.content || (sending ? t("typing") : "")}
                  </p>
                )}
              </li>
            ))}
          </ol>

          {error && <p role="alert" className="mx-3 rounded-lg bg-destructive/10 px-3 py-2 text-xs text-destructive">{error}</p>}

          <form className="border-t border-border p-3" onSubmit={send}>
            <div className="flex gap-2">
              <input
                aria-label={t("placeholder")}
                placeholder={t("placeholder")}
                value={input}
                onChange={(event) => setInput(event.target.value)}
                maxLength={4000}
                className="h-9 w-full rounded-md border border-input bg-background px-3 text-sm"
              />
              <Button type="submit" size="icon" aria-label={t("send")} disabled={sending || !input.trim()}>
                <Send className="size-4" />
              </Button>
            </div>
            <p className="mt-2 text-[11px] leading-snug text-muted-foreground">
              {t("privacyPrefix")}
              <a href="/privacidad" target="_blank" rel="noreferrer" className="underline">{t("privacyLink")}</a>
              {t("privacySuffix")}
            </p>
          </form>
        </section>
      )}

      <button type="button" onClick={() => setOpen((value) => !value)} aria-expanded={open} aria-label={open ? t("close") : t("open")}
        className="grid size-14 place-items-center rounded-full bg-primary text-primary-foreground shadow-xl transition hover:bg-primary/90">
        {open ? <X className="size-6" /> : <MessageCircle className="size-6" />}
      </button>
    </div>
  );
}
