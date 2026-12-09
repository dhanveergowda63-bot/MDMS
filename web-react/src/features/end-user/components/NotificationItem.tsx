import type { ReactNode } from "react";
import { Link } from "react-router-dom";
import { CircleAlert, CreditCard, Receipt, TrendingUp, Wrench } from "lucide-react";
import { formatDateTime } from "../../../shared/utils/format";
import type { NotificationType, UserNotification } from "../types/endUser";
import { useTranslation } from "../../../shared/i18n/useTranslation";
import { translateServerText } from "../../../shared/i18n/serverText";
import "./endUser.css";

// Icon and colour per notification type (colours are theme variables).
const looks: Record<NotificationType, { icon: ReactNode; tone: string }> = {
  "Bill generated": { icon: <Receipt size={18} />, tone: "primary" },
  "Payment received": { icon: <CreditCard size={18} />, tone: "success" },
  "Payment due soon": { icon: <CircleAlert size={18} />, tone: "warning" },
  "Payment overdue": { icon: <CircleAlert size={18} />, tone: "danger" },
  Alert: { icon: <CircleAlert size={18} />, tone: "warning" },
  "High consumption": { icon: <TrendingUp size={18} />, tone: "warning" },
  Maintenance: { icon: <Wrench size={18} />, tone: "neutral" },
};

interface NotificationItemProps {
  notification: UserNotification;
  onMarkRead?: (id: string) => void;
  busy?: boolean;
}

// One row of the Alerts list. Unread items get a highlight, bold title, a dot
// and a "Mark as read" button.
export default function NotificationItem({ notification: n, onMarkRead, busy }: NotificationItemProps) {
  // Types that are not in the list above get a neutral look instead of crashing.
  const look = looks[n.type] ?? { icon: <CircleAlert size={18} />, tone: "neutral" };
  const { t } = useTranslation();
  return (
    <li className={`notification ${n.read ? "" : "notification--unread"}`}>
      <span className={`notification__icon notification__icon--${look.tone}`} aria-hidden="true">
        {look.icon}
      </span>
      <div className="notification__body">
        <p className="notification__title">
          {translateServerText(n.title)}
          {!n.read && <span className="sr-only"> ({t("unread")})</span>}
        </p>
        <p className="notification__message">{translateServerText(n.message)}</p>
        {n.link && <Link to={n.link}>{t("View alert details")}</Link>}
        <p className="notification__meta">
          {t(n.type)} · {formatDateTime(n.createdAt)}
        </p>
      </div>
      {!n.read && (
        <div className="notification__actions">
          {onMarkRead && (
            <button
              type="button"
              className="notification__mark"
              onClick={() => onMarkRead(n.id)}
              disabled={busy}
            >
              {t("Mark as read")}
            </button>
          )}
          <span className="notification__dot" aria-hidden="true" />
        </div>
      )}
    </li>
  );
}
