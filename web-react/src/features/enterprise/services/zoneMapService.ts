import { getAll } from "../../../services/api";
import { getAllZonesDaily, getLatestDataDate } from "../../../services/mdms";
import type { AlertDto } from "../../../services/mdms";

export interface ZoneMapStat {
  id: string;
  name: string;
  latitude: number;
  longitude: number;
  users: number;
  monthKwh: number;
  criticalAlerts: number;
}

export interface ZoneMapData {
  month: string; // YYYY-MM, the newest month that has data
  zones: ZoneMapStat[];
}

// Everything the map markers show, from the API: users, this month's consumption
// and open critical alerts for each active zone.
export async function getZoneMapStats(signal?: AbortSignal): Promise<ZoneMapData> {
  // "This month" = the newest month with readings, so the map is never empty.
  const latest = await getLatestDataDate(signal);
  const month = latest.slice(0, 7);
  const [{ zones: allZones, rows: days }, alerts] = await Promise.all([
    getAllZonesDaily(Number(latest.slice(8, 10)), signal), // the 1st of the month up to the latest day
    getAll<AlertDto>("/alerts", { severity: "Critical", unresolved: true }, signal),
  ]);
  const zones = allZones.filter((z) => z.status === "Active");

  return {
    month,
    zones: zones
      .filter((z) => z.latitude !== undefined && z.longitude !== undefined)
      .map((z) => ({
        id: z.id,
        name: z.name,
        latitude: z.latitude as number,
        longitude: z.longitude as number,
        users: z.totalUsers,
        monthKwh: Math.round(days.filter((d) => d.zoneId === z.id).reduce((sum, d) => sum + d.totalKwh, 0)),
        criticalAlerts: alerts.filter((a) => String(a.zoneId) === z.id).length,
      })),
  };
}