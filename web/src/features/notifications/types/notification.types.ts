export type NotificationData = Record<string, string | number | boolean>;

export type InternalNotification = {
  id: string;
  type: string;
  data: NotificationData | null;
  link: string | null;
  createdAt: string;
  isRead: boolean;
};
