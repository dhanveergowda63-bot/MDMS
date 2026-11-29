import { useState } from "react";
import { BellOff, CircleAlert } from "lucide-react";
import EmptyState from "../../../shared/components/feedback/EmptyState";
import Skeleton from "../../../shared/components/feedback/Skeleton";
import PageHeader from "../../../shared/components/ui/PageHeader";
import Tabs from "../../../shared/components/ui/Tabs";
import { useApi } from "../../../shared/hooks/useApi";
import { demoAccounts } from "../../../shared/session/demoAccounts";
import { errorMessage } from "../../../shared/utils/format";
import NotificationItem from "../components/NotificationItem";
import { getNotifications, getUnreadCount } from "../services/notificationService";

type Filter = "all" | "unread";

export default function AlertsPage() {
  const customerId = demoAccounts.user.userId;
  const [filter, setFilter] = useState<Filter>("all");

  // The list reloads when the filter changes; the server does the filtering.
  const list = useApi(
    (signal) => getNotifications(customerId, filter === "unread", signal),
    `notifications:${customerId}:${filter}`,
  );
  const unread = useApi((signal) => getUnreadCount(customerId, signal), `unread:${customerId}`);

  const items = list.data ?? [];
  const showSkeleton = list.loading && items.length === 0;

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
      <ul className="notification-list" aria-label="Notifications">
        {items.map((n) => (
          <NotificationItem key={n.id} notification={n} />
        ))}
      </ul>
    );
  }

  return (
    <div className="page">
      <PageHeader title="Alerts & notifications" subtitle="Bills, payments, usage and maintenance updates." />
      <section className="card">
        <Tabs<Filter>
          label="Show notifications"
          value={filter}
          onChange={setFilter}
          tabs={[
            { id: "all", label: "All" },
            { id: "unread", label: unread.data ? `Unread (${unread.data})` : "Unread" },
          ]}
        />
        {content}
      </section>
    </div>
  );
}
