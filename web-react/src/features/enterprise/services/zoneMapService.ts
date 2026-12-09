import { getAll, shiftDate } from "../../../services/api";
import { findLatestReadingDay, getZoneDaily, mapZone } from "../../../services/mdms";
import type { AlertDto, ZoneDto } from "../../../services/mdms";
import { hasCoordinates } from "../../../shared/maps/geography";
import type { GeoMarker } from "../../../shared/maps/geography";
import type { Zone } from "../../../shared/types/models";

export type ZoneMarker = Zone & GeoMarker;

export async function getDashboardZones(signal: AbortSignal): Promise<Zone[]> {
  const zones = await getAll<ZoneDto>("/zones", { sort: "id" }, signal);
  return [...new Map(zones.map((zone) => [zone.id, mapZone(zone)])).values()];
}

export function getZoneMarkers(zones: readonly Zone[]): ZoneMarker[] {
  return zones.filter((zone): zone is ZoneMarker => zone.status === "Active" && hasCoordinates(zone));
}

export async function getOpenCriticalCounts(signal: AbortSignal): Promise<Map<string, number>> {
  const alerts = await getAll<AlertDto>("/alerts", { severity: "Critical", status: "Open", sort: "id" }, signal);
  const counts = new Map<string, number>();
  const seen = new Set<number>();
  for (const alert of alerts) {
    if (alert.severity !== "Critical" || alert.status !== "Open" || seen.has(alert.id)) continue;
    seen.add(alert.id);
    const id = String(alert.zoneId);
    counts.set(id, (counts.get(id) ?? 0) + 1);
  }
  return counts;
}

export interface DashboardZoneConsumption {
  zoneId: string;
  zone: string;
  kwh: number | null;
}

export async function getDashboardConsumption(zones: Zone[], chartDays: number, signal: AbortSignal) {
  const monthly = new Map<string, number | null>();
  const unavailable = new Map<string, unknown>();
  const averages = new Map<string, number>();
  const summarize = (month?: string) => ({
    month, monthly, unavailable,
    chart: zones.map(({ id, name }): DashboardZoneConsumption => ({ zoneId: id, zone: name, kwh: averages.get(id) ?? null }))
      .sort((a, b) => a.zone.localeCompare(b.zone)),
  });

  const meteredZones = zones.filter((zone) => zone.totalMeters > 0);
  let latest: string | null;
  try {
    latest = meteredZones.length ? await findLatestReadingDay(signal) : null;
  } catch (error) {
    signal.throwIfAborted();
    for (const zone of meteredZones) unavailable.set(zone.id, error);
    return summarize();
  }
  if (!latest) return summarize();

  const month = latest.slice(0, 7);
  const monthStart = `${month}-01`;
  const chartStart = shiftDate(latest, 1 - chartDays);
  const from = monthStart < chartStart ? monthStart : chartStart;
  // The API aggregates one zone at a time. Share the range read between the chart and popup.
  for (let i = 0; i < zones.length; i += 6) {
    signal.throwIfAborted();
    await Promise.all(zones.slice(i, i + 6).map(async (zone) => {
      try {
        const readings = zone.totalMeters > 0 ? await getZoneDaily(zone.id, from, latest, signal) : [];
        const monthRows = readings.filter((row) => row.date >= monthStart);
        monthly.set(zone.id, monthRows.length ? monthRows.reduce((sum, row) => sum + row.totalKwh, 0) : null);
        const chartRows = readings.filter((row) => row.date >= chartStart);
        if (chartRows.length) {
          averages.set(zone.id, chartRows.reduce((sum, row) => sum + row.totalKwh, 0) / chartDays);
        }
      } catch (error) {
        signal.throwIfAborted();
        unavailable.set(zone.id, error);
      }
    }));
  }
  return summarize(month);
}

export type DashboardConsumption = Awaited<ReturnType<typeof getDashboardConsumption>>;
