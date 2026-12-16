import { describe, expect, it, vi } from "vitest";
import { dispatchNotification, notificationTopic, onNotification } from "./live-events";
import type { InternalNotification } from "./types/notification.types";

const notification: InternalNotification = {
  id: "113218ad-f5de-47fc-86c8-3b73bf193bb4",
  type: "meeting.booked",
  data: { name: "Ana" },
  link: "/dashboard/meetings",
  createdAt: "2026-12-16T18:00:00+00:00",
  isRead: false,
};

describe("live notification events", () => {
  it("delivers notifications to window subscribers until unsubscribed", () => {
    const received = vi.fn();
    const unsubscribe = onNotification(received);

    dispatchNotification(notification);
    expect(received).toHaveBeenCalledWith(notification);

    unsubscribe();
    dispatchNotification(notification);
    expect(received).toHaveBeenCalledTimes(1);
  });

  it("groups notification types by topic", () => {
    expect(notificationTopic("meeting.booked")).toBe("meetings");
    expect(notificationTopic("meeting.cancelled")).toBe("meetings");
    expect(notificationTopic("payment.approved")).toBe("payments");
    expect(notificationTopic("milestone.overdue")).toBe("payments");
    expect(notificationTopic("receipt.registered")).toBe("payments");
    expect(notificationTopic("quote.client-signed")).toBe("payments");
    expect(notificationTopic("lead.created")).toBe("leads");
    expect(notificationTopic("future.event")).toBe("other");
  });
});
