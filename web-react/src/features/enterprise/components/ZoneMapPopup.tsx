import { Link } from "react-router-dom";
import StatusBadge from "../../../shared/components/data/StatusBadge";
import type { ApiResult } from "../../../shared/hooks/useApi";
import { formatKwh, formatNumber } from "../../../shared/utils/format";
import type { DashboardConsumption, ZoneMarker } from "../services/zoneMapService";

const reportMonth = new Intl.DateTimeFormat("en-IN", { month: "short", year: "numeric", timeZone: "UTC" });

interface Props {
  zone: ZoneMarker;
  consumption: ApiResult<DashboardConsumption>;
  alerts: ApiResult<Map<string, number>>;
}

function consumptionValue(zone: ZoneMarker, consumption: Props["consumption"]) {
  if (zone.totalMeters === 0) return "No readings yet";
  if (consumption.loading) return "Loading…";
  if (consumption.error || !consumption.data || consumption.data.unavailable.has(zone.id)) return "Unavailable";
  const kwh = consumption.data.monthly.get(zone.id);
  return kwh == null ? "No readings yet" : formatKwh(kwh);
}

export default function ZoneMapPopup({ zone, consumption, alerts }: Props) {
  const month = consumption.loading || consumption.error ? undefined : consumption.data?.month;
  const period = month ? reportMonth.format(new Date(`${month}-01T00:00:00Z`)) : undefined;
  const critical = alerts.loading ? "Loading…" : alerts.error || !alerts.data
    ? "Unavailable" : formatNumber(alerts.data.get(zone.id) ?? 0, 0);

  return (
    <div className="mdms-map__info">
      <strong className="mdms-map__name">{zone.name}</strong>
      <div className="mdms-map__location">
        <span>{zone.location}</span>
        <StatusBadge status={zone.status} />
      </div>
      <dl className="mdms-map__metrics">
        <dt>Customers</dt><dd>{formatNumber(zone.totalUsers, 0)}</dd>
        <dt>Meters</dt><dd>{formatNumber(zone.totalMeters, 0)}</dd>
        <dt>Consumption{period && <small>{period}</small>}</dt><dd>{consumptionValue(zone, consumption)}</dd>
        <dt>Open critical alerts</dt><dd>{critical}</dd>
      </dl>
      <Link className="link" to={`/enterprise/zones/${zone.id}`}>View zone details</Link>
    </div>
  );
}
