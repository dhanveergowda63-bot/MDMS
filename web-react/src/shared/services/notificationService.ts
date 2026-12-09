import API from "../../services/http";
import { V1, getCount, getJson } from "../../services/api";
import type { PagedResult } from "../../services/api";
import { mapNotification } from "../../features/end-user/services/notificationService";
import type { NotificationDto } from "../../features/end-user/services/notificationService";

// Any user's notification, as shown in the header bell.
export interface BellNotification {
  id: string;
  userId: string;
  type: string;
  title: string;
  message: string;
  link?: string | null;
  createdAt: string;
  read: boolean;
}

// The newest `count` notifications of a user.
export const getLatestNotifications = async (
  userId: string,
  count: number,
  signal?: AbortSignal,
): Promise<BellNotification[]> =>
  (await getJson<PagedResult<NotificationDto>>("/notifications", { userId, pageSize: count }, signal)).items.map(
    mapNotification(userId),
  );

// Counted by the server; nothing is downloaded.
export const getUnreadNotificationCount = (userId: string, signal?: AbortSignal) =>
  getCount("/notifications", { userId, unread: true }, signal);

// Sent on `window` after notifications are marked read, so the bell and the
// Alerts page both reload, wherever the change was made.
export const NOTIFICATIONS_CHANGED = "mdms:notifications-changed";
const announceChange = () => window.dispatchEvent(new Event(NOTIFICATIONS_CHANGED));

// Runs `onChange` whenever notifications change. Returns the function that stops it.
export function onNotificationsChanged(onChange: () => void): () => void {
  window.addEventListener(NOTIFICATIONS_CHANGED, onChange);
  return () => window.removeEventListener(NOTIFICATIONS_CHANGED, onChange);
}

// Saves the read state on the server, so it stays read after a refresh.
// Agreed contract (write endpoints, not in the API yet): POST /notifications/{id}/read -> 204.
export async function markNotificationRead(id: string): Promise<void> {
  await API.post(`${V1}/notifications/${encodeURIComponent(id)}/read`);
  announceChange();
}

// Agreed contract: POST /notifications/read-all?userId= -> { updated: number }.
export async function markAllNotificationsRead(userId: string): Promise<number> {
  const res = await API.post<{ updated: number }>(`${V1}/notifications/read-all`, null, { params: { userId } });
  announceChange();
  return res.data.updated;
}
