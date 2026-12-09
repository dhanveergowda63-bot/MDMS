import { getJson } from "../../../services/api";
import { mapAlert } from "../../../services/mdms";
import type { AlertDto } from "../../../services/mdms";

interface EnterpriseSummary {
  totalZones: number;
  totalMeters: number;
  criticalAlerts: number;
  unresolvedCriticalByZone?: Record<string, number>;
  averageDailyByZone: { zoneId: number; zoneName: string; avgDailyKwh: number }[];
  recentCriticalAlerts: AlertDto[];
}

export async function getEnterpriseDashboard(signal: AbortSignal) {
  const summary = await getJson<EnterpriseSummary>("/dashboards/enterprise", undefined, signal);
  return {
    ...summary,
    criticalByZone: new Map(Object.entries(summary.unresolvedCriticalByZone ?? {})),
    chart: summary.averageDailyByZone.map((zone) => ({
      zoneId: String(zone.zoneId), zone: zone.zoneName, kwh: zone.avgDailyKwh,
    })),
    recent: summary.recentCriticalAlerts.map(mapAlert),
  };
}
