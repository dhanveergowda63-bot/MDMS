import { useState } from "react";
import { useNavigate } from "react-router-dom";
import { Activity, Bell, FileText, Gauge, Plus } from "lucide-react";
import PageHeader from "../../../shared/components/ui/PageHeader";
import StatCard from "../../../shared/components/ui/StatCard";
import Button from "../../../shared/components/ui/Button";
import ChartCard from "../../../shared/components/charts/ChartCard";
import ConsumptionChart from "../../../shared/components/charts/ConsumptionChart";
import type { TimeRange } from "../../../shared/components/charts/TimeRangeToggle";
import { usePollingApi } from "../../../shared/hooks/usePollingApi";
import { hasCoordinates } from "../../../shared/maps/geography";
import { errorMessage, formatNumber, formatPercent } from "../../../shared/utils/format";
import MeterMap from "../components/MeterMap";
import { useCurrentZone } from "../hooks/useCurrentZone";
import { getZoneDashboard } from "../services/dashboardService";
import { monthByWeek, toDailyPoints } from "../utils/consumption";

import { useTranslation } from "../../../shared/i18n/useTranslation";

export default function ZoneDashboard() {
  const navigate = useNavigate();
  const [mapVersion, setMapVersion] = useState(0);
  const { zoneId, zoneName, zone } = useCurrentZone(mapVersion);
  const [range, setRange] = useState<TimeRange>("week");
  const { t } = useTranslation();

  const dashboard = usePollingApi((signal) => getZoneDashboard(zoneId, signal), `zone-dashboard:${zoneId}`, mapVersion);
  const summary = dashboard.data;
  const days = summary?.history ?? [];
  const change = summary?.changePercent;
  const daily = days.map((d) => ({ date: d.date, kwh: d.totalKwh }));
  const chartData = range === "week" ? toDailyPoints(daily.slice(-7)) : monthByWeek(daily);

  return (
    <div className="page">
      <PageHeader
        title="Zone dashboard"
        subtitle={t("Zone: {zone}", { zone: zoneName })}
        actions={
          <>
            <Button variant="primary" icon={<Plus size={16} />} onClick={() => navigate("/zone/meters?add=1")}>
              Add meter
            </Button>
            <Button icon={<FileText size={16} />} onClick={() => navigate("/zone/reports")}>
              Generate report
            </Button>
          </>
        }
      />

      <div className="grid grid--stats">
        <StatCard
          label="Active meters"
          icon={<Gauge size={18} />}
          tone="success"
          loading={dashboard.loading}
          value={summary ? formatNumber(summary.activeMeters, 0) : "—"}
          hint={summary ? t("of {count} meters in the zone", { count: summary.totalMeters }) : undefined}
          link={{ to: "/zone/meters", label: "Meters" }}
        />
        <StatCard
          label="Average usage"
          icon={<Activity size={18} />}
          tone={change != null && change > 10 ? "warning" : "energy"}
          loading={dashboard.loading}
          value={change != null ? formatPercent(change) : "—"}
          hint={
            summary?.thisMonthAvgKwhPerMeter != null && summary.baselineAvgKwhPerMeter != null
              ? t("{now} kWh per meter/day this month vs {before} before", {
                  now: formatNumber(summary.thisMonthAvgKwhPerMeter),
                  before: formatNumber(summary.baselineAvgKwhPerMeter),
                })
              : undefined
          }
          link={{ to: "/zone/reports", label: "Reports" }}
        />
        <StatCard
          label="Pending alerts"
          icon={<Bell size={18} />}
          tone={(summary?.criticalAlerts ?? 0) > 0 ? "danger" : (summary?.pendingAlerts ?? 0) > 0 ? "warning" : "success"}
          loading={dashboard.loading}
          value={summary ? formatNumber(summary.pendingAlerts, 0) : "—"}
          hint={summary?.criticalAlerts != null ? t(
            summary.criticalAlerts === 1 ? "{count} unresolved critical alert" : "{count} unresolved critical alerts",
            { count: formatNumber(summary.criticalAlerts, 0) },
          ) : "Open or acknowledged"}
          link={{ to: "/zone/alerts?status=Unresolved", label: "Alerts" }}
        />
      </div>

      {Boolean(dashboard.error && summary) && <p className="muted" role="status">{t("Could not refresh dashboard.")}</p>}
      <MeterMap
        key={zoneId}
        zoneId={zoneId}
        zoneCenter={zone && hasCoordinates(zone) ? zone : undefined}
        version={mapVersion}
        alerts={{ ...dashboard, data: summary?.alertsByMeter }}
        onRefresh={() => setMapVersion((version) => version + 1)}
      />

      <ChartCard
        title="Zone consumption"
        subtitle={range === "week" ? "Total kWh per day, last 7 days" : "Total kWh per week, this month"}
        range={range}
        ranges={["week", "month"]}
        onRangeChange={setRange}
        loading={dashboard.loading}
        error={!summary && dashboard.error ? errorMessage(dashboard.error) : undefined}
        empty={chartData.length === 0}
      >
        <ConsumptionChart
          data={chartData}
          xKey="label"
          series={[{ key: "kwh", name: "Consumption" }]}
          type={range === "week" ? "line" : "bar"}
          animate={false}
        />
      </ChartCard>
    </div>
  );
}
