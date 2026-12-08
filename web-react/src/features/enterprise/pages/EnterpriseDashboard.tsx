import { Link } from "react-router-dom";
import { Bell, Layers, Zap } from "lucide-react";
import PageHeader from "../../../shared/components/ui/PageHeader";
import StatCard from "../../../shared/components/ui/StatCard";
import ChartCard from "../../../shared/components/charts/ChartCard";
import ConsumptionChart from "../../../shared/components/charts/ConsumptionChart";
import StatusBadge from "../../../shared/components/data/StatusBadge";
import EmptyState from "../../../shared/components/feedback/EmptyState";
import Skeleton from "../../../shared/components/feedback/Skeleton";
import { useApi } from "../../../shared/hooks/useApi";
import { errorMessage, formatDateTime, formatNumber } from "../../../shared/utils/format";
import {
  countAllMeters,
  countCriticalAlerts,
  getRecentCriticalAlerts,
} from "../services/dashboardService";
import ZoneMap from "../components/ZoneMap";
import { getDashboardConsumption, getDashboardZones, getOpenCriticalCounts } from "../services/zoneMapService";
import { refreshZones, useZoneRevision } from "../services/zoneRefresh";

import { useTranslation } from "../../../shared/i18n/useTranslation";

const CHART_DAYS = 30;
const RECENT_ALERTS = 5;

export default function EnterpriseDashboard() {
  const revision = useZoneRevision();
  const { t } = useTranslation();
  const zones = useApi(async (signal) => ({ revision, zones: await getDashboardZones(signal) }), `zones:${revision}`);
  const metres = useApi(countAllMeters, `meters:${revision}`);
  const critical = useApi(countCriticalAlerts, `critical:${revision}`);
  const recent = useApi((signal) => getRecentCriticalAlerts(RECENT_ALERTS, signal), `recent:${revision}`);
  const snapshot = zones.data;
  const consumption = useApi(
    (signal) => getDashboardConsumption(snapshot?.zones ?? [], CHART_DAYS, signal),
    snapshot ? `consumption:${snapshot.revision}` : null,
  );
  const openCritical = useApi(
    getOpenCriticalCounts,
    snapshot?.zones.some((zone) => zone.status === "Active") ? `open-critical:${snapshot.revision}` : null,
  );
  const chartError = zones.error || consumption.error;
  const failedConsumption = consumption.data?.unavailable.size ?? 0;
  const chart = consumption.data?.chart ?? [];

  return (
    <div className="page">
      <PageHeader title="Enterprise dashboard" subtitle="Overview of all zones" />

      <div className="grid grid--stats">
        <StatCard
          label="Total zones"
          icon={<Layers size={18} />}
          loading={zones.loading}
          value={snapshot ? formatNumber(snapshot.zones.length, 0) : "—"}
          link={{ to: "/enterprise/zones", label: "Zones" }}
        />
        <StatCard
          label="Total meters"
          icon={<Zap size={18} />}
          loading={metres.loading}
          value={metres.error ? "—" : formatNumber(metres.data ?? 0, 0)}
          hint="Across all zones"
          link={{ to: "/enterprise/meters", label: "Meters" }}
        />
        <StatCard
          label="Critical alerts"
          icon={<Bell size={18} />}
          tone={(critical.data ?? 0) > 0 ? "danger" : "success"}
          loading={critical.loading}
          value={critical.error ? "—" : formatNumber(critical.data ?? 0, 0)}
          hint="Open or acknowledged"
          link={{ to: "/enterprise/alerts", label: "Alerts" }}
        />
      </div>
      <ZoneMap zones={zones} consumption={consumption} alerts={openCritical} onRefresh={refreshZones} />
      <div className="grid grid--2">
        <ChartCard
          title="Average consumption per zone"
          subtitle={`${t("kWh per day, last {days} days", { days: CHART_DAYS })}${failedConsumption && chart.length ? ` · ${t("Some zones unavailable")}` : ""}`}
          loading={zones.loading || consumption.loading}
          error={chartError ? errorMessage(chartError) : failedConsumption && !chart.length ? "Consumption is unavailable." : undefined}
          empty={chart.length === 0}
        >
          <ConsumptionChart
            data={chart}
            xKey="zone"
            series={[{ key: "kwh", name: "Average per day" }]}
            type="bar"
          />
        </ChartCard>

        <section className="card">
          <h2 className="card__title">{t("Recent critical alerts")}</h2>
          {recent.loading ? (
            <Skeleton height={200} radius={8} />
          ) : recent.error ? (
            <EmptyState tone="error" title="Could not load alerts" message={errorMessage(recent.error)} />
          ) : (recent.data ?? []).length === 0 ? (
            <EmptyState title="No critical alerts" message="Nothing needs attention right now." />
          ) : (
            <>
              <ul style={{ listStyle: "none", margin: 0, padding: 0 }}>
                {(recent.data ?? []).map((a) => (
                  <li key={a.id} style={{ padding: "10px 0", borderBottom: "1px solid var(--border)" }}>
                    <div className="row">
                      <StatusBadge status={a.severity} />
                      <strong>{t(a.type)}</strong>
                    </div>
                    <div className="muted">
                      {a.meterId} · {a.zoneName} · {formatDateTime(a.createdAt)}
                    </div>
                  </li>
                ))}
              </ul>
              <p style={{ marginTop: 12 }}>
                <Link to="/enterprise/alerts" className="link">
                  {t("View all alerts")}
                </Link>
              </p>
            </>
          )}
        </section>
      </div>
    </div>
  );
}
