import { getAll } from "../../../services/api";
import type { NotificationType, UserNotification } from "../types/endUser";

export interface NotificationDto {
  id: number;
  type: string;
  title: string;
  message: string;
  link?: string | null;
  createdAt: string;
  readAt: string | null;
  read: boolean;
}

export const mapNotification =
  (userId: string) =>
  (n: NotificationDto): UserNotification => ({
    id: String(n.id),
    userId,
    type: n.type as NotificationType,
    title: n.title,
    message: n.message,
    link: n.link,
    createdAt: n.createdAt,
    read: n.read,
  });

// A customer's notifications, newest first. With unreadOnly, the server
// returns only unread ones.
export const getNotifications = async (userId: string, unreadOnly: boolean, signal?: AbortSignal) =>
  (await getAll<NotificationDto>("/notifications", { userId, unread: unreadOnly || undefined }, signal)).map(
    mapNotification(userId),
  );
