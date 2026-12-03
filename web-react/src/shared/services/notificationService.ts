import API from "../../services/http";
import { eq, fetchAll, fetchCount, fetchPage } from "../../services/query";

// Any user's notification, as shown in the header bell.
export interface BellNotification {
  id: string;
  userId: string;
  type: string;
  title: string;
  message: string;
  createdAt: string;
  read: boolean;
}

// The newest `count` notifications of a user.
export const getLatestNotifications = async (userId: string, count: number, signal?: AbortSignal) =>
  (
    await fetchPage<BellNotification>(
      "/notifications",
      { perPage: count, sort: { field: "createdAt", direction: "desc" }, where: { userId: eq(userId) } },
      signal,
    )
  ).data;

// Counted by the server; nothing is downloaded.
export const getUnreadNotificationCount = (userId: string, signal?: AbortSignal) =>
  fetchCount("/notifications", { userId: eq(userId), read: eq(false) }, signal);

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
export async function markNotificationRead(id: string): Promise<void> {
  await API.patch(`/notifications/${encodeURIComponent(id)}`, { read: true });
  announceChange();
}

// JSON Server has no "update many", so each unread notification is updated (in parallel).
export async function markAllNotificationsRead(userId: string): Promise<number> {
  const unread = await fetchAll<BellNotification>("/notifications", {
    where: { userId: eq(userId), read: eq(false) },
  });
  await Promise.all(
    unread.map((n) => API.patch(`/notifications/${encodeURIComponent(n.id)}`, { read: true })),
  );
  announceChange();
  return unread.length;
}