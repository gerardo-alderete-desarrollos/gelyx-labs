"use client";

import { internalNotificationsSchema } from "@/features/notifications/schemas/notification.schema";
import type { InternalNotification } from "@/features/notifications/types/notification.types";
import { fetchBff } from "@/lib/api/browser-client";

async function list(): Promise<InternalNotification[]> {
  const response = await fetchBff("/api/notifications");
  if (!response.ok) throw new Error("request_failed");
  return internalNotificationsSchema.parse(await response.json());
}

async function send(path: string): Promise<void> {
  const response = await fetchBff(path, { method: "POST" });
  if (!response.ok) {
    const body: unknown = await response.json().catch(() => null);
    throw new Error(
      typeof body === "object" && body !== null && "code" in body && typeof body.code === "string"
        ? body.code
        : "request_failed",
    );
  }
}

export const notificationsService = {
  list,
  markRead: (id: string) => send(`/api/notifications/${encodeURIComponent(id)}/read`),
  markAllRead: () => send("/api/notifications/read-all"),
};
