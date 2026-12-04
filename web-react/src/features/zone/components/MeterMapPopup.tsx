import { Link } from "react-router-dom";
import StatusBadge from "../../../shared/components/data/StatusBadge";
import type { Meter } from "../../../shared/types/models";
import { formatDate, formatDateTime, formatKwh, formatNumber } from "../../../shared/utils/format";
import type { MeterAlertSummary, MeterMapStatus } from "../utils/meterMapStatus";

interface Props {
  meter: Meter;
  status: MeterMapStatus;
  alerts: Readonly<MeterAlertSummary> | undefined;
  alertsLoading: boolean;
}

export default function MeterMapPopup({ meter, status, alerts, alertsLoading }: Props) {
  return (
    <div className="mdms-map__info meter-map__popup">
      <strong className="mdms-map__name">{meter.id}</strong>
      <div>{meter.ownerName}<br /><span className="muted">{meter.address}</span></div>
      <dl className="mdms-map__metrics">
        <dt>Zone</dt><dd>{meter.zoneName}</dd>
        <dt>Tariff</dt><dd>{meter.tariffCategory}</dd>
        <dt>Meter status</dt><dd><StatusBadge status={meter.status} /></dd>
        <dt>Map status</dt><dd>{status}</dd>
        <dt>Installed on</dt><dd>{formatDate(meter.installedDate)}</dd>
        <dt>Last register reading</dt>
        <dd>
          {meter.lastReadingKwh == null ? "No readings yet." : formatKwh(meter.lastReadingKwh, 2)}
          {meter.lastReadingAt && <small>{formatDateTime(meter.lastReadingAt)}</small>}
        </dd>
        {alerts && (
          <>
            <dt>Unresolved critical alerts</dt>
            <dd>
              {formatNumber(alerts.openCritical + alerts.acknowledgedCritical, 0)}
              <small>{formatNumber(alerts.openCritical, 0)} open · {formatNumber(alerts.acknowledgedCritical, 0)} acknowledged</small>
            </dd>
            <dt>Unresolved warning alerts</dt><dd>{formatNumber(alerts.warning, 0)}</dd>
          </>
        )}
      </dl>
      {!alerts && <span className="muted">{alertsLoading ? "Loading alerts…" : "Alert information unavailable."}</span>}
      {alerts?.latest && (
        <div>
          <strong>Latest unresolved alert</strong>
          <div>{alerts.latest.message || alerts.latest.type}</div>
          <div className="muted">{alerts.latest.severity} · {alerts.latest.status} · {formatDateTime(alerts.latest.createdAt)}</div>
        </div>
      )}
      <Link className="link" to={`/zone/meters/${encodeURIComponent(meter.id)}`}>View meter details</Link>
    </div>
  );
}
