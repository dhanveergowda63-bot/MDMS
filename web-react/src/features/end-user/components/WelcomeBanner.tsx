import { Gauge, RefreshCw } from "lucide-react";
import Skeleton from "../../../shared/components/feedback/Skeleton";
import { formatDate, formatDateTime } from "../../../shared/utils/format";
import { useTranslation } from "../../../shared/i18n/useTranslation";
import "./endUser.css";

interface WelcomeBannerProps {
  name?: string;
  zoneName?: string;
  meterId?: string;
  lastSyncedAt?: string | null; // ISO date and time of the meter's last reading
  loading?: boolean;
}

// Top of the end-user dashboard: who is logged in, where, and how fresh the data is.
export default function WelcomeBanner({
  name,
  zoneName,
  meterId,
  lastSyncedAt,
  loading,
}: WelcomeBannerProps) {
  const firstName = name?.split(" ")[0];
  const { t } = useTranslation();

  return (
    <section className="card welcome-banner">
      <div>
        <h1 className="welcome-banner__title">
          {loading ? <Skeleton width={220} height={28} /> : t("Welcome, {name}", { name: firstName ?? "" })}
        </h1>
        <p className="welcome-banner__sub muted">
          {formatDate(new Date().toISOString())}
          {zoneName && ` · ${t("Zone: {zone}", { zone: zoneName })}`}
        </p>
      </div>
      {!loading && (
        <div className="welcome-banner__meta">
          <span>
            <RefreshCw size={14} aria-hidden="true" /> {t("Last synced {time}", { time: formatDateTime(lastSyncedAt) })}
          </span>
          <span>
            <Gauge size={14} aria-hidden="true" /> {t("Data source: Smart meter {id}", { id: meterId ?? "" })}
          </span>
        </div>
      )}
    </section>
  );
}
