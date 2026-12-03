import { eq, fetchAll, fetchPage } from "../../../services/query";
import type { Zone } from "../../../shared/types/models";

interface DailyRow {
  zoneId: string;
  date: string;
  totalKwh: number;
}

interface AlertRow {
  zoneId: string;
}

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
  const latest = await fetchPage<DailyRow>(
    "/zoneDailyConsumption",
    { perPage: 1, sort: { field: "date", direction: "desc" } },
    signal,
  );
  const month = latest.data[0]?.date.slice(0, 7) ?? new Date().toISOString().slice(0, 7);

  const [zones, days, alerts] = await Promise.all([
    fetchAll<Zone>("/zones", { where: { status: eq("Active") } }, signal),
    fetchAll<DailyRow>("/zoneDailyConsumption", { where: { date: { gte: `${month}-01` } } }, signal),
    fetchAll<AlertRow>(
      "/alerts",
      { where: { severity: eq("Critical"), status: { ne: "Resolved" } } },
      signal,
    ),
  ]);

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
        criticalAlerts: alerts.filter((a) => a.zoneId === z.id).length,
      })),
  };
}