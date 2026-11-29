import type { ReactNode } from "react";
import { CircleAlert, CreditCard, Receipt, TrendingUp, Wrench } from "lucide-react";
import { formatDateTime } from "../../../shared/utils/format";
import type { NotificationType, UserNotification } from "../types/endUser";
import "./endUser.css";

// Icon and colour per notification type (colours are theme variables).
const looks: Record<NotificationType, { icon: ReactNode; tone: string }> = {
  "Bill generated": { icon: <Receipt size={18} />, tone: "primary" },
  "Payment received": { icon: <CreditCard size={18} />, tone: "success" },
  "Payment due soon": { icon: <CircleAlert size={18} />, tone: "warning" },
  "Payment overdue": { icon: <CircleAlert size={18} />, tone: "danger" },
  "High consumption": { icon: <TrendingUp size={18} />, tone: "warning" },
  Maintenance: { icon: <Wrench size={18} />, tone: "neutral" },
};

// One row of the Alerts list. Unread items get a highlight, bold title and a dot.
export default function NotificationItem({ notification: n }: { notification: UserNotification }) {
  const look = looks[n.type];
  return (
    <li className={`notification ${n.read ? "" : "notification--unread"}`}>
      <span className={`notification__icon notification__icon--${look.tone}`} aria-hidden="true">
        {look.icon}
      </span>
      <div className="notification__body">
        <p className="notification__title">
          {n.title}
          {!n.read && <span className="sr-only"> (unread)</span>}
        </p>
        <p className="notification__message">{n.message}</p>
        <p className="notification__meta">
          {n.type} · {formatDateTime(n.createdAt)}
        </p>
      </div>
      {!n.read && <span className="notification__dot" aria-hidden="true" />}
    </li>
  );
}
