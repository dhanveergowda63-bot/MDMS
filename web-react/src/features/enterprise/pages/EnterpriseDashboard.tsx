import { Link } from "react-router-dom";
import { Bell, Layers, Zap } from "lucide-react";
import PageHeader from "../../../shared/components/ui/PageHeader";
import StatCard from "../../../shared/components/ui/StatCard";
import ChartCard from "../../../shared/components/charts/ChartCard";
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
import ZoneConsumptionChart from "../components/ZoneConsumptionChart";
import { getDashboardConsumption, getDashboardZones, getOpenCriticalCounts } from "../services/zoneMapService";
import { refreshZones, useZoneRevision } from "../services/zoneRefresh";

const CHART_DAYS = 30;
const RECENT_ALERTS = 5;

export default function EnterpriseDashboard() {
  const revision = useZoneRevision();
  const zoneRequest = useApi(async (signal) => {
    try {
      return { snapshot: { revision, zones: await getDashboardZones(signal) } };
    } catch (error) {
      signal.throwIfAborted();
      return { error };
    }
  }, `zones:${revision}`);
  const zones = {
    loading: zoneRequest.loading,
    data: zoneRequest.data?.snapshot,
    error: zoneRequest.loading ? undefined : zoneRequest.data?.error,
  };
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
  const chartLoading = zones.loading || consumption.loading;
  const chart = consumption.data;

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
      <div className="grid grid--2 enterprise-dashboard__charts">
        <ChartCard
          title="Average consumption per zone"
          subtitle={`kWh per day, last ${CHART_DAYS} days`}
          loading={chartLoading}
          error={chartError ? errorMessage(chartError) : undefined}
          empty={!chart?.chart.length}
          emptyMessage="Zones will appear here as they are added."
          height={chartLoading ? 232 : "auto"}
        >
          {chart && <ZoneConsumptionChart data={chart.chart} unavailable={chart.unavailable} />}
        </ChartCard>

        <section className="card">
          <h2 className="card__title">Recent critical alerts</h2>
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
                      <strong>{a.type}</strong>
                    </div>
                    <div className="muted">
                      {a.meterId} · {a.zoneName} · {formatDateTime(a.createdAt)}
                    </div>
                  </li>
                ))}
              </ul>
              <p style={{ marginTop: 12 }}>
                <Link to="/enterprise/alerts" className="link">
                  View all alerts
                </Link>
              </p>
            </>
          )}
        </section>
      </div>
    </div>
  );
}
