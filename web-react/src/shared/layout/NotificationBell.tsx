import { useEffect, useRef, useState } from "react";
import { Link } from "react-router-dom";
import { Bell } from "lucide-react";
import { useToast } from "../components/feedback/toast-context";
import { useApi } from "../hooks/useApi";
import { formatDateTime } from "../utils/format";
import { useTranslation } from "../i18n/useTranslation";
import { translateServerText } from "../i18n/serverText";
import {
  getLatestNotifications,
  getUnreadNotificationCount,
  markAllNotificationsRead,
  markNotificationRead,
  onNotificationsChanged,
} from "../services/notificationService";

const LATEST_COUNT = 8;
const REFRESH_MS = 60_000; // check for new notifications every minute

interface NotificationBellProps {
  userId: string;
  alertsPath: string;
}

export default function NotificationBell({ userId, alertsPath }: NotificationBellProps) {
  const { showToast } = useToast();
  const { t } = useTranslation();
  const [open, setOpen] = useState(false);
  const [busy, setBusy] = useState(false);
  // Changing this number makes the requests run again (after a change, or every minute).
  const [version, setVersion] = useState(0);
  const rootRef = useRef<HTMLDivElement>(null);

  const count = useApi((s) => getUnreadNotificationCount(userId, s), `bell-count:${userId}:${version}`);
  // The list is loaded only while the dropdown is open (null key = don't fetch).
  const latest = useApi(
    (s) => getLatestNotifications(userId, LATEST_COUNT, s),
    open ? `bell-list:${userId}:${version}` : null,
  );
  const unread = count.data ?? 0;
  const items = latest.data ?? [];

  useEffect(() => {
    const timer = setInterval(() => setVersion((v) => v + 1), REFRESH_MS);
    return () => clearInterval(timer);
  }, []);

  // Reload when notifications are marked read anywhere, e.g. on the Alerts page.
  useEffect(() => onNotificationsChanged(() => setVersion((v) => v + 1)), []);

  // Close on a click outside the bell, or on Escape.
  useEffect(() => {
    if (!open) return;
    const onPointer = (e: MouseEvent) => {
      if (!rootRef.current?.contains(e.target as Node)) setOpen(false);
    };
    const onKey = (e: KeyboardEvent) => {
      if (e.key === "Escape") setOpen(false);
    };
    document.addEventListener("mousedown", onPointer);
    document.addEventListener("keydown", onKey);
    return () => {
      document.removeEventListener("mousedown", onPointer);
      document.removeEventListener("keydown", onKey);
    };
  }, [open]);

  const run = async (action: () => Promise<unknown>) => {
    setBusy(true);
    try {
      await action();
      setVersion((v) => v + 1); // reload the count and the list
    } catch {
      showToast("Could not update notifications. Please try again.", "error");
    } finally {
      setBusy(false);
    }
  };

  return (
    <div className="bell" ref={rootRef}>
      <button
        type="button"
        className="icon-btn"
        aria-label={t("Notifications, {count} unread", { count: unread })}
        aria-haspopup="true"
        aria-expanded={open}
        onClick={() => setOpen((o) => !o)}
      >
        <Bell size={20} />
        {unread > 0 && <span className="count-badge">{unread > 99 ? "99+" : unread}</span>}
      </button>

      {open && (
        <div className="menu bell__panel" role="dialog" aria-label={t("Notifications")}>
          <div className="bell__head">
            <strong>{t("Notifications")}</strong>
            <button
              type="button"
              className="bell__link"
              onClick={() => run(() => markAllNotificationsRead(userId))}
              disabled={busy || unread === 0}
            >
              {t("Mark all as read")}
            </button>
          </div>

          {latest.loading && items.length === 0 ? (
            <p className="bell__empty">{t("Loading…")}</p>
          ) : latest.error ? (
            <p className="bell__empty">{t("Could not load notifications.")}</p>
          ) : items.length === 0 ? (
            <p className="bell__empty">{t("You have no notifications.")}</p>
          ) : (
            <ul className="bell__list">
              {items.map((n) => (
                <li key={n.id} className={`bell__item ${n.read ? "" : "bell__item--unread"}`}>
                  <div className="bell__text">
                    <span className="bell__title">{translateServerText(n.title)}</span>
                    <span className="bell__message">{translateServerText(n.message)}</span>
                    {n.link && <Link to={n.link} onClick={() => setOpen(false)}>{t("View alert details")}</Link>}
                    <span className="bell__time">{formatDateTime(n.createdAt)}</span>
                  </div>
                  {!n.read && (
                    <button
                      type="button"
                      className="bell__link"
                      onClick={() => run(() => markNotificationRead(n.id))}
                      disabled={busy}
                    >
                      {t("Mark as read")}
                    </button>
                  )}
                </li>
              ))}
            </ul>
          )}

          <Link to={alertsPath} className="bell__footer" onClick={() => setOpen(false)}>
            {t("View all alerts")}
          </Link>
        </div>
      )}
    </div>
  );
}
