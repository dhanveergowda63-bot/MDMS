import { getJson } from "../../../services/api";
import type { ZoneDailyConsumption } from "../types/zone";
import type { MeterAlertSummary } from "../utils/meterMapStatus";

interface ZoneSummary {
  totalMeters: number;
  activeMeters: number;
  pendingAlerts: number;
  criticalAlerts: number | null;
  thisMonthAvgKwhPerMeter: number | null;
  baselineAvgKwhPerMeter: number | null;
  changePercent: number | null;
  history: ZoneDailyConsumption[];
  meterAlerts?: {
    meterId: number;
    openCritical: number;
    acknowledgedCritical: number;
    warnings: number;
    latestAlert: MeterAlertSummary["latest"] | null;
  }[];
}

export async function getZoneDashboard(zoneId: string, signal: AbortSignal) {
  const summary = await getJson<ZoneSummary>(`/dashboards/zone/${encodeURIComponent(zoneId)}`, undefined, signal);
  const alertsByMeter = new Map<number, MeterAlertSummary>(
    (summary.meterAlerts ?? []).map((alert) => [alert.meterId, {
      openCritical: alert.openCritical,
      acknowledgedCritical: alert.acknowledgedCritical,
      warning: alert.warnings,
      latest: alert.latestAlert ?? undefined,
    }]),
  );
  return { ...summary, alertsByMeter };
}
