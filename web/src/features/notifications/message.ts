import type { InternalNotification } from "@/features/notifications/types/notification.types";

type Translate = (key: string, values?: Record<string, string | number>) => string;

const typeKeys: Record<string, string> = {
  "lead.created": "types.leadCreated",
  "meeting.booked": "types.meetingBooked",
  "quote.client-signed": "types.quoteClientSigned",
  "receipt.registered": "types.receiptRegistered",
  "milestone.overdue": "types.milestoneOverdue",
  "payment.approved": "types.paymentApproved",
  "meeting.cancelled": "types.meetingCancelled",
  "meeting.rescheduled": "types.meetingRescheduled",
};

/**
 * Renders a notification with the locale catalog. The API stores a type and a
 * JSON payload, never a translated message.
 */
export function notificationMessage(notification: InternalNotification, t: Translate): string {
  const key = typeKeys[notification.type];
  if (!key) return notification.type;

  const values = Object.fromEntries(
    Object.entries(notification.data ?? {}).map(([name, value]) => [name, String(value)]),
  );
  return t(key, values);
}
