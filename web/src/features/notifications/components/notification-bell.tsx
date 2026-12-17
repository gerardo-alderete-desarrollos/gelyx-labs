"use client";

import Link from "next/link";
import { Bell } from "lucide-react";
import { useTranslations } from "next-intl";
import { useMutation, useQueryClient } from "@tanstack/react-query";
import { notificationsQueryKey, useNotificationStream, useNotifications } from "@/features/notifications/hooks/use-notifications";
import { notificationMessage } from "@/features/notifications/message";
import { notificationsService } from "@/features/notifications/services/notifications.service";

export function NotificationBell() {
  const t = useTranslations("notifications");
  const queryClient = useQueryClient();
  const query = useNotifications();
  useNotificationStream();

  const refresh = () => queryClient.invalidateQueries({ queryKey: notificationsQueryKey });
  const markAllRead = useMutation({ mutationFn: notificationsService.markAllRead, onSuccess: refresh });
  const markRead = useMutation({ mutationFn: notificationsService.markRead, onSuccess: refresh });

  const items = query.data ?? [];
  const unread = items.filter((item) => !item.isRead).length;

  return (
    <details className="group relative">
      <summary
        className="relative flex cursor-pointer list-none items-center rounded-xl border border-border bg-card p-2 hover:bg-muted"
        aria-label={t("bellLabel")}
      >
        <Bell className="size-5" />
        {unread > 0 && (
          <span className="absolute -right-1 -top-1 grid size-5 place-items-center rounded-full bg-destructive text-[10px] font-semibold text-white">
            {unread > 9 ? "9+" : unread}
          </span>
        )}
      </summary>
      <div className="absolute right-0 z-[var(--z-dropdown)] mt-2 w-80 max-w-[calc(100vw-2rem)] rounded-xl border border-border bg-card p-2 shadow-xl">
        <div className="flex items-center justify-between px-2 py-1">
          <p className="text-sm font-semibold">{t("title")}</p>
          {unread > 0 && (
            <button
              type="button"
              className="min-h-6 py-1 text-xs text-primary hover:underline"
              disabled={markAllRead.isPending}
              onClick={() => markAllRead.mutate()}
            >
              {t("markAllRead")}
            </button>
          )}
        </div>
        <div className="max-h-96 overflow-y-auto">
          {query.isPending && <p className="px-2 py-3 text-sm text-muted-foreground">{t("loading")}</p>}
          {!query.isPending && items.length === 0 && <p className="px-2 py-3 text-sm text-muted-foreground">{t("empty")}</p>}
          {items.map((item) => {
            const content = (
              <>
                <span className={`mt-1 size-2 shrink-0 rounded-full ${item.isRead ? "bg-transparent" : "bg-primary"}`} />
                <span className="min-w-0">
                  <span className="block text-sm">{notificationMessage(item, t)}</span>
                  <span className="block text-xs text-muted-foreground">
                    {new Date(item.createdAt).toLocaleString("es-MX")}
                  </span>
                </span>
              </>
            );
            const className = "flex w-full items-start gap-2 rounded-lg px-2 py-2 text-left hover:bg-muted";
            return item.link ? (
              <Link key={item.id} href={item.link} className={className} onClick={() => { if (!item.isRead) markRead.mutate(item.id); }}>
                {content}
              </Link>
            ) : (
              <button key={item.id} type="button" className={className} onClick={() => { if (!item.isRead) markRead.mutate(item.id); }}>
                {content}
              </button>
            );
          })}
        </div>
      </div>
    </details>
  );
}
