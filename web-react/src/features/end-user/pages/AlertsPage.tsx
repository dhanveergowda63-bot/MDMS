import { useEffect, useState } from "react";
import { Link } from "react-router-dom";
import { BellOff, CheckCheck, CircleAlert } from "lucide-react";
import { useCurrentUser } from "../../../shared/auth/auth-context";
import DataTable from "../../../shared/components/data/DataTable";
import type { Column } from "../../../shared/components/data/DataTable";
import StatusBadge from "../../../shared/components/data/StatusBadge";
import EmptyState from "../../../shared/components/feedback/EmptyState";
import Skeleton from "../../../shared/components/feedback/Skeleton";
import { useToast } from "../../../shared/components/feedback/toast-context";
import Button from "../../../shared/components/ui/Button";
import PageHeader from "../../../shared/components/ui/PageHeader";
import Tabs from "../../../shared/components/ui/Tabs";
import { usePollingApi } from "../../../shared/hooks/usePollingApi";
import { useApi } from "../../../shared/hooks/useApi";
import {
  markAllNotificationsRead,
  markNotificationRead,
  onNotificationsChanged,
} from "../../../shared/services/notificationService";
import { errorMessage, formatDateTime } from "../../../shared/utils/format";
import type { Alert } from "../../../shared/types/models";
import { getCustomerMeterAlerts } from "../../zone/services/alertService";
import { translateServerText } from "../../../shared/i18n/serverText";
import { translate } from "../../../shared/i18n/i18n";
import NotificationItem from "../components/NotificationItem";
import { useLayoutContext } from "../../../shared/layout/layout-context";
import { getNotifications } from "../services/notificationService";

import { useTranslation } from "../../../shared/i18n/useTranslation";

type Filter = "all" | "unread";
const ALERT_PAGE_SIZE = 10;
const alertColumns: Column<Alert>[] = [
  {
    key: "type", header: "Alert type", render: (alert) => (
      <><strong>{translate(alert.type)}</strong><div className="muted">{translateServerText(alert.message)}</div></>
    ),
  },
  {
    key: "meterId", header: "Meter", render: (alert) => (
      <Link className="link" to={`/user/meter-data?meter=${encodeURIComponent(alert.meterId)}`}>{alert.meterId}</Link>
    ),
  },
  { key: "severity", header: "Severity", render: (alert) => <StatusBadge status={alert.severity} /> },
  { key: "status", header: "Status", render: (alert) => <StatusBadge status={alert.status} /> },
  { key: "createdAt", header: "Raised", render: (alert) => formatDateTime(alert.createdAt) },
];

export default function AlertsPage() {
  // The logged-in customer, not a fixed demo account.
  const customerId = useCurrentUser().id;
  const { showToast } = useToast();
  const [filter, setFilter] = useState<Filter>("all");
  const [alertPage, setAlertPage] = useState(1);
  const [busy, setBusy] = useState(false);
  const { t } = useTranslation();
  const { unreadNotifications: unreadCount } = useLayoutContext();
  // Changing this number reloads the list.
  const [version, setVersion] = useState(0);

  // Reload when notifications are marked read anywhere, e.g. in the header bell.
  useEffect(() => onNotificationsChanged(() => setVersion((v) => v + 1)), []);

  // The list reloads when the filter changes; the server does the filtering.
  const list = usePollingApi(
    (signal) => getNotifications(customerId, filter === "unread", signal),
    `notifications:${customerId}:${filter}`,
    version,
  );
  const alerts = useApi(
    (signal) => getCustomerMeterAlerts(alertPage, ALERT_PAGE_SIZE, signal),
    `customer-meter-alerts:${customerId}:${alertPage}`,
  );

  const items = list.data ?? [];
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
  if (list.error && !list.data) {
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
      <section className="page" aria-labelledby="customer-meter-alerts-title">
        <h2 className="card__title" id="customer-meter-alerts-title" style={{ margin: 0 }}>{t("Meter alerts")}</h2>
        <DataTable
          columns={alertColumns}
          rows={alerts.data?.data ?? []}
          rowKey={(alert) => alert.id}
          loading={alerts.loading}
          error={alerts.error ? errorMessage(alerts.error) : undefined}
          emptyTitle="No alerts"
          pagination={{ page: alertPage, pageSize: ALERT_PAGE_SIZE, total: alerts.data?.items ?? 0, onPageChange: setAlertPage }}
        />
      </section>
    </div>
  );
}
