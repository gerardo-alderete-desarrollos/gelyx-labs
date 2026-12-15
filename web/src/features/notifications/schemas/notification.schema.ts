import { z } from "zod";

export const internalNotificationSchema = z.object({
  id: z.string().uuid(),
  type: z.string().min(1),
  data: z.record(z.string(), z.union([z.string(), z.number(), z.boolean()])).nullable(),
  link: z.string().nullable(),
  createdAt: z.iso.datetime({ offset: true }),
  isRead: z.boolean(),
});

export const internalNotificationsSchema = z.array(internalNotificationSchema);
