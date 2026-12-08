import { useEffect, useState } from "react";
import { BellOff, CheckCheck, CircleAlert } from "lucide-react";
import { useCurrentUser } from "../../../shared/auth/auth-context";
import EmptyState from "../../../shared/components/feedback/EmptyState";
import Skeleton from "../../../shared/components/feedback/Skeleton";
import { useToast } from "../../../shared/components/feedback/toast-context";
import Button from "../../../shared/components/ui/Button";
import PageHeader from "../../../shared/components/ui/PageHeader";
import Tabs from "../../../shared/components/ui/Tabs";
import { useApi } from "../../../shared/hooks/useApi";
import {
  markAllNotificationsRead,
  markNotificationRead,
  onNotificationsChanged,
} from "../../../shared/services/notificationService";
import { errorMessage } from "../../../shared/utils/format";
import NotificationItem from "../components/NotificationItem";
import { getNotifications, getUnreadCount } from "../services/notificationService";

import { useTranslation } from "../../../shared/i18n/useTranslation";

type Filter = "all" | "unread";

export default function AlertsPage() {
  // The logged-in customer, not a fixed demo account.
  const customerId = useCurrentUser().id;
  const { showToast } = useToast();
  const [filter, setFilter] = useState<Filter>("all");
  const [busy, setBusy] = useState(false);
  const { t } = useTranslation();
  // Changing this number reloads the list and the unread count.
  const [version, setVersion] = useState(0);

  // Reload when notifications are marked read anywhere, e.g. in the header bell.
  useEffect(() => onNotificationsChanged(() => setVersion((v) => v + 1)), []);

  // The list reloads when the filter changes; the server does the filtering.
  const list = useApi(
    (signal) => getNotifications(customerId, filter === "unread", signal),
    `notifications:${customerId}:${filter}:${version}`,
  );
  const unread = useApi(
    (signal) => getUnreadCount(customerId, signal),
    `unread:${customerId}:${version}`,
  );

  const items = list.data ?? [];
  const unreadCount = unread.data ?? 0;
  const showSkeleton = list.loading && items.length === 0;

  // Saves on the server; the change event then reloads this page and the bell.
  const run = async (action: () => Promise<unknown>, done: string) => {
    setBusy(true);
    try {
      await action();
      showToast(done, "success");
    } catch {
      showToast("Could not update notifications. Please try again.", "error");
    } finally {
      setBusy(false);
    }
  };

  let content;
  if (list.error) {
    content = (
      <EmptyState
        tone="error"
        icon={<CircleAlert size={28} />}
        title="Could not load notifications"
        message={errorMessage(list.error)}
      />
    );
  } else if (showSkeleton) {
    content = (
      <div className="page">
        {Array.from({ length: 4 }, (_, i) => (
          <Skeleton key={i} height={56} radius={8} />
        ))}
      </div>
    );
  } else if (items.length === 0) {
    content = (
      <EmptyState
        icon={<BellOff size={28} />}
        title={filter === "unread" ? "You're all caught up" : "No notifications yet"}
        message={
          filter === "unread"
            ? "You have no unread notifications."
            : "Bills, payments, usage and maintenance updates will appear here."
        }
      />
    );
  } else {
    content = (
      <ul className="notification-list" aria-label={t("Notifications")}>
        {items.map((n) => (
          <NotificationItem
            key={n.id}
            notification={n}
            busy={busy}
            onMarkRead={(id) => run(() => markNotificationRead(id), "Marked as read.")}
          />
        ))}
      </ul>
    );
  }

  return (
    <div className="page">
      <PageHeader
        title="Alerts & notifications"
        subtitle="Bills, payments, usage and maintenance updates."
        actions={
          <Button
            icon={<CheckCheck size={16} />}
            onClick={() => run(() => markAllNotificationsRead(customerId), "All notifications marked as read.")}
            disabled={busy || unreadCount === 0}
          >
            Mark all as read
          </Button>
        }
      />
      <section className="card">
        <Tabs<Filter>
          label="Show notifications"
          value={filter}
          onChange={setFilter}
          tabs={[
            { id: "all", label: "All" },
            { id: "unread", label: unreadCount ? t("Unread ({count})", { count: unreadCount }) : "Unread" },
          ]}
        />
        {content}
      </section>
    </div>
  );
}
