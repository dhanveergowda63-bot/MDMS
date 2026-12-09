import { Link } from "react-router-dom";
import StatusBadge from "../../../shared/components/data/StatusBadge";
import type { ApiResult } from "../../../shared/hooks/useApi";
import { formatKwh, formatMonth, formatNumber } from "../../../shared/utils/format";
import type { ZoneMonthlyConsumption, ZoneMarker } from "../services/zoneMapService";
import { useTranslation } from "../../../shared/i18n/useTranslation";


interface Props {
  zone: ZoneMarker;
  consumption: ApiResult<ZoneMonthlyConsumption>;
  alerts: ApiResult<Map<string, number>>;
}

function consumptionValue(zone: ZoneMarker, consumption: Props["consumption"]) {
  if (zone.totalMeters === 0) return "No readings yet";
  if (consumption.loading) return "Loading…";
  if (consumption.error || !consumption.data) return "Unavailable";
  const kwh = consumption.data.kwh;
  return kwh == null ? "No readings yet" : formatKwh(kwh);
}

export default function ZoneMapPopup({ zone, consumption, alerts }: Props) {
  const { t } = useTranslation();
  const month = consumption.data?.month;
  const period = month ? formatMonth(month) : undefined;
  const critical = alerts.loading ? "Loading…" : !alerts.data
    ? "Unavailable" : formatNumber(alerts.data.get(zone.id) ?? 0, 0);

  return (
    <div className="mdms-map__info">
      <strong className="mdms-map__name">{zone.name}</strong>
      <div className="mdms-map__location">
        <span>{zone.location}</span>
        <StatusBadge status={zone.status} />
      </div>
      <dl className="mdms-map__metrics">
        <dt>{t("Customers")}</dt><dd>{formatNumber(zone.totalUsers, 0)}</dd>
        <dt>{t("Meters")}</dt><dd>{formatNumber(zone.totalMeters, 0)}</dd>
        <dt>{t("Consumption")}{period && <small>{period}</small>}</dt><dd>{t(consumptionValue(zone, consumption))}</dd>
        <dt>{t("Unresolved critical alerts")}</dt><dd>{t(critical)}</dd>
      </dl>
      <Link className="link" to={`/enterprise/zones/${zone.id}`}>{t("View zone details")}</Link>
    </div>
  );
}
