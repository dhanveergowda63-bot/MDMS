import { hasCoordinates } from "../../../shared/maps/geography";
import type { Coordinates } from "../../../shared/maps/geography";
import type { Alert, Meter, MeterStatus } from "../../../shared/types/models";

export type LocatedMeter = Meter & Coordinates;

export const meterMapColors = {
  Healthy: "#059669",
  Warning: "#D97706",
  Critical: "#DC2626",
  Pending: "#2563EB",
  Deactivated: "#64748B",
  Unknown: "#2563EB",
};

export type MeterMapStatus = keyof typeof meterMapColors;

export interface MeterAlertSummary {
  openCritical: number;
  acknowledgedCritical: number;
  warning: number;
  latest?: Pick<Alert, "type" | "message" | "severity" | "status" | "createdAt">;
}

export const noMeterAlerts: Readonly<MeterAlertSummary> = { openCritical: 0, acknowledgedCritical: 0, warning: 0 };

export function getMeterLocations(meters: readonly Meter[], zoneId: string) {
  const unique = new Map<string, Meter>();
  for (const meter of meters) {
    if (meter.zoneId === zoneId) unique.set(meter.id, meter);
  }

  const mapped: LocatedMeter[] = [];
  const unmapped: Meter[] = [];
  for (const meter of unique.values()) {
    if (hasCoordinates(meter)) mapped.push(meter);
    else unmapped.push(meter);
  }

  const total = unique.size;
  return { mapped, unmapped, total, coverage: total ? mapped.length / total * 100 : 0 };
}

export function summarizeMeterAlerts(alerts: readonly Alert[], zoneId: string) {
  const summaries = new Map<string, MeterAlertSummary>();
  const seen = new Set<string>();
  for (const alert of alerts) {
    if (alert.zoneId !== zoneId || (alert.status !== "Open" && alert.status !== "Acknowledged") || seen.has(alert.id)) continue;
    seen.add(alert.id);
    const summary = summaries.get(alert.meterId) ?? { ...noMeterAlerts };
    if (alert.severity === "Warning") summary.warning++;
    if (alert.severity === "Critical") {
      if (alert.status === "Open") summary.openCritical++;
      else summary.acknowledgedCritical++;
    }
    if (!summary.latest || Date.parse(alert.createdAt) > Date.parse(summary.latest.createdAt)) summary.latest = alert;
    summaries.set(alert.meterId, summary);
  }
  return summaries;
}

// An undefined summary means the alert request has not produced a usable snapshot.
export function classifyMeter(status: MeterStatus, alerts: Readonly<MeterAlertSummary> | undefined): MeterMapStatus {
  if (status === "Deactivated") return "Deactivated";
  if (alerts && (alerts.openCritical || alerts.acknowledgedCritical)) return "Critical";
  if (alerts?.warning) return "Warning";
  if (status === "Pending") return "Pending";
  if (status === "Active" && alerts) return "Healthy";
  return "Unknown";
}
