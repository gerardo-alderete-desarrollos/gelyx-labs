import { describe, expect, it } from "vitest";
import { notificationMessage } from "@/features/notifications/message";

const t = (key: string, values?: Record<string, string | number>) => `${key}:${JSON.stringify(values ?? {})}`;

describe("notificationMessage", () => {
  it("maps a known type to its translation with the payload values", () => {
    expect(notificationMessage({
      id: "113218ad-f5de-47fc-86c8-3b73bf193bb4",
      type: "lead.created",
      data: { name: "Ana", ignored: true },
      link: "/dashboard/leads",
      createdAt: "2026-12-15T18:00:00+00:00",
      isRead: false,
    }, t)).toBe('types.leadCreated:{"name":"Ana","ignored":"true"}');
  });

  it("maps overdue payment milestones", () => {
    expect(notificationMessage({
      id: "113218ad-f5de-47fc-86c8-3b73bf193bb4",
      type: "milestone.overdue",
      data: { project: "Acme", concept: "Anticipo", amount: "1,500.00" },
      link: "/dashboard/client-projects",
      createdAt: "2026-12-15T18:00:00+00:00",
      isRead: false,
    }, t)).toBe('types.milestoneOverdue:{"project":"Acme","concept":"Anticipo","amount":"1,500.00"}');
  });

  it("falls back to the raw type for unknown notifications", () => {
    expect(notificationMessage({
      id: "113218ad-f5de-47fc-86c8-3b73bf193bb4",
      type: "future.event",
      data: null,
      link: null,
      createdAt: "2026-12-15T18:00:00+00:00",
      isRead: true,
    }, t)).toBe("future.event");
  });
});
