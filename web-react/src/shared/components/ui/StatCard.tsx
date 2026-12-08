import type { ReactNode } from "react";
import { Link } from "react-router-dom";
import { ChevronRight } from "lucide-react";
import Skeleton from "../feedback/Skeleton";
import "./ui.css";
import { useTranslation } from "../../i18n/useTranslation";

interface StatCardProps {
  label: string;
  value: ReactNode;
  hint?: ReactNode;
  icon?: ReactNode;
  link?: { to: string; label: string };
  tone?: "default" | "success" | "warning" | "danger" | "energy" | "analytics";
  loading?: boolean;
}

export default function StatCard({
  label,
  value,
  hint,
  icon,
  link,
  tone = "default",
  loading,
}: StatCardProps) {
  const { t, tn } = useTranslation();
  return (
    <div className={`card stat-card stat-card--${tone}`}>
      <span className="stat-card__label">{t(label)}</span>
      {icon && <span className="stat-card__icon">{icon}</span>}
      <div className="stat-card__value mono">
        {loading ? <Skeleton width="60%" height={30} /> : value}
      </div>
      {hint && !loading && <div className="stat-card__hint">{tn(hint)}</div>}
      {link && (
        <Link to={link.to} className="link stat-card__link">
          {t(link.label)} <ChevronRight size={14} />
        </Link>
      )}
    </div>
  );
}
