import { Link } from "react-router-dom";
import { Bell, CircleCheck, Clock, Layers, Receipt, Zap } from "lucide-react";
import PageHeader from "../../../shared/components/ui/PageHeader";
import StatCard from "../../../shared/components/ui/StatCard";
import ChartCard from "../../../shared/components/charts/ChartCard";
import StatusBadge from "../../../shared/components/data/StatusBadge";
import EmptyState from "../../../shared/components/feedback/EmptyState";
import Skeleton from "../../../shared/components/feedback/Skeleton";
import { usePollingApi } from "../../../shared/hooks/usePollingApi";
import { useApi } from "../../../shared/hooks/useApi";
import { errorMessage, formatCurrency, formatDateTime, formatMonth, formatNumber } from "../../../shared/utils/format";
import { getEnterpriseDashboard } from "../services/dashboardService";
import { getLatestBillSummary } from "../services/billingService";
import ZoneMap from "../components/ZoneMap";
import ZoneConsumptionChart from "../components/ZoneConsumptionChart";
import { getDashboardZones } from "../services/zoneMapService";
import { refreshZones, useZoneRevision } from "../services/zoneRefresh";

import { useTranslation } from "../../../shared/i18n/useTranslation";

const CHART_DAYS = 30;

export default function EnterpriseDashboard() {
  const revision = useZoneRevision();
  const { t } = useTranslation();
  const zones = usePollingApi(async (signal) => ({ zones: await getDashboardZones(signal) }), "zones", revision);
  const dashboard = usePollingApi(getEnterpriseDashboard, "enterprise", revision);
  const billing = useApi(getLatestBillSummary, "latest-bill-summary");
  const summary = dashboard.data;
  const recent = summary?.recent ?? [];
  const b = billing.data;
  const money = (n: number | undefined) => (billing.error || n === undefined ? "—" : formatCurrency(n));

  return (
    <div className="page">
      <PageHeader title="Enterprise dashboard" subtitle="Overview of all zones" />

      <div className="grid grid--stats">
        <StatCard
          label="Total zones"
          icon={<Layers size={18} />}
          loading={dashboard.loading}
          value={summary ? formatNumber(summary.totalZones, 0) : "—"}
          link={{ to: "/enterprise/zones", label: "Zones" }}
        />
        <StatCard
          label="Total meters"
          icon={<Zap size={18} />}
          loading={dashboard.loading}
          value={summary ? formatNumber(summary.totalMeters, 0) : "—"}
          hint="Across all zones"
          link={{ to: "/enterprise/meters", label: "Meters" }}
        />
        <StatCard
          label="Critical alerts"
          icon={<Bell size={18} />}
          tone={(summary?.criticalAlerts ?? 0) > 0 ? "danger" : "success"}
          loading={dashboard.loading}
          value={summary ? formatNumber(summary.criticalAlerts, 0) : "—"}
          hint="Open or acknowledged"
          link={{ to: "/enterprise/alerts?severity=Critical&status=Unresolved", label: "Alerts" }}
        />
      </div>
      <div className="grid grid--stats">
        <StatCard
          label={b ? t("Billed for {month}", { month: formatMonth(b.month) }) : "Billed"}
          icon={<Receipt size={18} />}
          loading={billing.loading}
          value={money(b?.billed)}
          hint={billing.error ? errorMessage(billing.error) : b && (b.bills === 0 ? "Not generated yet" : t("{count} bills", { count: formatNumber(b.bills, 0) }))}
          link={{ to: "/enterprise/billing", label: "Billing" }}
        />
        <StatCard
          label="Collected"
          icon={<CircleCheck size={18} />}
          tone="success"
          loading={billing.loading}
          value={money(b?.collected)}
          hint={b && t("{count} paid bills", { count: formatNumber(b.paid, 0) })}
        />
        <StatCard
          label="Outstanding"
          icon={<Clock size={18} />}
          tone={b && b.overdue > 0 ? "danger" : b && b.outstanding > 0 ? "warning" : undefined}
          loading={billing.loading}
          value={money(b?.outstanding)}
          hint={b && t("{pending} pending · {overdue} overdue", { pending: formatNumber(b.pending, 0), overdue: formatNumber(b.overdue, 0) })}
        />
      </div>
      {Boolean(dashboard.error && summary) && <p className="muted" role="status">{t("Could not refresh dashboard.")}</p>}
      <ZoneMap zones={zones} alerts={{ ...dashboard, data: summary?.criticalByZone }} onRefresh={refreshZones} />
      <div className="grid grid--2 enterprise-dashboard__charts">
        <ChartCard
          title="Average consumption per zone"
          subtitle={t("kWh per day, last {days} days", { days: CHART_DAYS })}
          loading={dashboard.loading}
          error={!summary && dashboard.error ? errorMessage(dashboard.error) : undefined}
          empty={!summary?.chart.length}
          emptyMessage="Zones will appear here as they are added."
          height={dashboard.loading ? 232 : "auto"}
        >
          {summary && <ZoneConsumptionChart data={summary.chart} />}
        </ChartCard>

        <section className="card">
          <h2 className="card__title">{t("Recent critical alerts")}</h2>
          {dashboard.loading ? (
            <Skeleton height={200} radius={8} />
          ) : !summary && dashboard.error ? (
            <EmptyState tone="error" title="Could not load alerts" message={errorMessage(dashboard.error)} />
          ) : recent.length === 0 ? (
            <EmptyState title="No critical alerts" message="Nothing needs attention right now." />
          ) : (
            <>
              <ul style={{ listStyle: "none", margin: 0, padding: 0 }}>
                {recent.map((a) => (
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
                <Link to="/enterprise/alerts?severity=Critical&status=Unresolved" className="link">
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
