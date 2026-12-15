import { beforeEach, describe, expect, it, vi } from "vitest";

const { fetchBff } = vi.hoisted(() => ({ fetchBff: vi.fn() }));
vi.mock("@/lib/api/browser-client", () => ({ fetchBff }));

import { notificationsService } from "@/features/notifications/services/notifications.service";

const notification = {
  id: "113218ad-f5de-47fc-86c8-3b73bf193bb4",
  type: "lead.created",
  data: { name: "Ana" },
  link: "/dashboard/leads",
  createdAt: "2026-12-15T18:00:00+00:00",
  isRead: false,
};

describe("notificationsService", () => {
  beforeEach(() => fetchBff.mockReset());

  it("lists and parses the notifications", async () => {
    fetchBff.mockResolvedValue(new Response(JSON.stringify([notification]), { status: 200 }));

    await expect(notificationsService.list()).resolves.toEqual([notification]);
    expect(fetchBff).toHaveBeenCalledWith("/api/notifications");
  });

  it("marks one notification as read with a POST", async () => {
    fetchBff.mockResolvedValue(new Response(null, { status: 204 }));

    await notificationsService.markRead(notification.id);

    expect(fetchBff).toHaveBeenCalledWith(`/api/notifications/${notification.id}/read`, { method: "POST" });
  });

  it("marks all notifications as read", async () => {
    fetchBff.mockResolvedValue(new Response(null, { status: 204 }));

    await notificationsService.markAllRead();

    expect(fetchBff).toHaveBeenCalledWith("/api/notifications/read-all", { method: "POST" });
  });

  it("surfaces the API error code", async () => {
    fetchBff.mockResolvedValue(new Response(JSON.stringify({ code: "notification_not_found" }), { status: 404 }));

    await expect(notificationsService.markRead(notification.id)).rejects.toThrow("notification_not_found");
  });
});
