import "./data.css";
import { useTranslation } from "../../i18n/useTranslation";

export type BadgeTone = "success" | "warning" | "danger" | "info" | "neutral";

// Default colour per status/severity name used anywhere in the app.
const toneByStatus: Record<string, BadgeTone> = {
  Active: "success",
  Paid: "success",
  Resolved: "success",
  Success: "success",
  Pending: "warning",
  Warning: "warning",
  Acknowledged: "neutral",
  Info: "info",
  Open: "warning",
  Overdue: "danger",
  Critical: "danger",
  Failed: "danger",
  Deactivated: "neutral",
};

interface StatusBadgeProps {
  status: string;
  tone?: BadgeTone;
}

export default function StatusBadge({ status, tone }: StatusBadgeProps) {
  const { t } = useTranslation();
  const resolved = tone ?? toneByStatus[status] ?? "neutral";
  return <span className={`badge badge--${resolved}`}>{t(status)}</span>;
}
