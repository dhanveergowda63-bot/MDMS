import { Link } from "react-router-dom";
import StatusBadge from "../../../shared/components/data/StatusBadge";
import type { Meter } from "../../../shared/types/models";
import { formatDate, formatDateTime, formatKwh, formatNumber } from "../../../shared/utils/format";
import type { MeterAlertSummary, MeterMapStatus } from "../utils/meterMapStatus";
import { useTranslation } from "../../../shared/i18n/useTranslation";

interface Props {
  meter: Meter;
  status: MeterMapStatus;
  alerts: Readonly<MeterAlertSummary> | undefined;
  alertsLoading: boolean;
}

export default function MeterMapPopup({ meter, status, alerts, alertsLoading }: Props) {
  const { t } = useTranslation();
  return (
    <div className="mdms-map__info meter-map__popup">
      <strong className="mdms-map__name">{meter.id}</strong>
      <div>{meter.ownerName}<br /><span className="muted">{meter.address}</span></div>
      <dl className="mdms-map__metrics">
        <dt>{t("Zone")}</dt><dd>{meter.zoneName}</dd>
        <dt>{t("Tariff")}</dt><dd>{t(meter.tariffCategory)}</dd>
        <dt>{t("Meter status")}</dt><dd><StatusBadge status={meter.status} /></dd>
        <dt>{t("Map status")}</dt><dd>{t(status)}</dd>
        <dt>{t("Installed on")}</dt><dd>{formatDate(meter.installedDate)}</dd>
        <dt>{t("Last register reading")}</dt>
        <dd>
          {meter.lastReadingKwh == null ? t("No readings yet.") : formatKwh(meter.lastReadingKwh, 3)}
          {meter.lastReadingAt && <small>{formatDateTime(meter.lastReadingAt, true)}</small>}
        </dd>
        {alerts && (
          <>
            <dt>{t("Unresolved critical alerts")}</dt>
            <dd>
              {formatNumber(alerts.openCritical + alerts.acknowledgedCritical, 0)}
              <small>
                {t("{open} open · {acknowledged} acknowledged", {
                  open: formatNumber(alerts.openCritical, 0),
                  acknowledged: formatNumber(alerts.acknowledgedCritical, 0),
                })}
              </small>
            </dd>
            <dt>{t("Unresolved warning alerts")}</dt><dd>{formatNumber(alerts.warning, 0)}</dd>
          </>
        )}
      </dl>
      {!alerts && <span className="muted">{t(alertsLoading ? "Loading alerts…" : "Alert information unavailable.")}</span>}
      {alerts?.latest && (
        <div>
          <strong>{t("Latest unresolved alert")}</strong>
          <div>{alerts.latest.message || t(alerts.latest.type)}</div>
          <div className="muted">{t(alerts.latest.severity)} · {t(alerts.latest.status)} · {formatDateTime(alerts.latest.createdAt)}</div>
        </div>
      )}
      <Link className="link" to={`/zone/meters/${encodeURIComponent(meter.id)}`}>{t("View meter details")}</Link>
    </div>
  );
}
