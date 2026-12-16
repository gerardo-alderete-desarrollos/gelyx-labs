"use client";

import { useEffect } from "react";
import { useQuery, useQueryClient } from "@tanstack/react-query";
import { useTranslations } from "next-intl";
import { dispatchNotification } from "@/features/notifications/live-events";
import { notificationMessage } from "@/features/notifications/message";
import { notificationsService } from "@/features/notifications/services/notifications.service";
import type { InternalNotification } from "@/features/notifications/types/notification.types";
import { notify } from "@/lib/notify";

export const notificationsQueryKey = ["notifications"] as const;

export function useNotifications() {
  return useQuery({
    queryKey: notificationsQueryKey,
    queryFn: notificationsService.list,
    refetchInterval: 60_000,
  });
}

/**
 * Subscribes to the SSE stream through the BFF. Every pushed notification
 * refreshes the list and shows a toast through the shared notify helper.
 */
export function useNotificationStream() {
  const queryClient = useQueryClient();
  const t = useTranslations("notifications");

  useEffect(() => {
    const source = new EventSource("/api/notifications/stream");
    source.onmessage = (event) => {
      try {
        const notification = JSON.parse(event.data) as InternalNotification;
        void queryClient.invalidateQueries({ queryKey: notificationsQueryKey });
        dispatchNotification(notification);
        notify.info(notificationMessage(notification, t));
      } catch {
        // Ignore malformed events; the next one will retry.
      }
    };
    return () => source.close();
  }, [queryClient, t]);
}
