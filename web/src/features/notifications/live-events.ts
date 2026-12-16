import type { InternalNotification } from "./types/notification.types";

export const NOTIFICATION_EVENT = "gelyx:notification";

/** Rebroadcasts SSE notifications on the window so any page can react live. */
export function dispatchNotification(notification: InternalNotification): void {
  if (typeof window === "undefined") return;
  window.dispatchEvent(new CustomEvent<InternalNotification>(NOTIFICATION_EVENT, { detail: notification }));
}

export function onNotification(handler: (notification: InternalNotification) => void): () => void {
  if (typeof window === "undefined") return () => {};
  const listener = (event: Event) => handler((event as CustomEvent<InternalNotification>).detail);
  window.addEventListener(NOTIFICATION_EVENT, listener);
  return () => window.removeEventListener(NOTIFICATION_EVENT, listener);
}

/** Groups a notification type by the data it changes, so pages refresh only when relevant. */
export function notificationTopic(type: string): "meetings" | "payments" | "leads" | "other" {
  if (type.startsWith("meeting.")) return "meetings";
  if (type.startsWith("payment.") || type.startsWith("milestone.") || type.startsWith("receipt.") || type.startsWith("quote.")) return "payments";
  if (type.startsWith("lead.")) return "leads";
  return "other";
}
