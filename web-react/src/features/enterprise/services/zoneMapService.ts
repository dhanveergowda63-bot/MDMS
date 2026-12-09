import { getAll } from "../../../services/api";
import { findLatestReadingDay, getZoneDaily, mapZone } from "../../../services/mdms";
import type { ZoneDto } from "../../../services/mdms";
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

export interface DashboardZoneConsumption {
  zoneId: string;
  zone: string;
  kwh: number | null;
}

export async function getZoneMonthlyConsumption(zoneId: string, signal: AbortSignal) {
  const latest = await findLatestReadingDay(signal);
  if (!latest) return { month: undefined, kwh: null };
  const month = latest.slice(0, 7);
  const rows = await getZoneDaily(zoneId, `${month}-01`, latest, signal);
  return { month, kwh: rows.length ? rows.reduce((total, row) => total + row.totalKwh, 0) : null };
}

export type ZoneMonthlyConsumption = Awaited<ReturnType<typeof getZoneMonthlyConsumption>>;
