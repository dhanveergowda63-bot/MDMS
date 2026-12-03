import { getAll, getPage, toSort } from "../../../services/api";
import { getAllZonesDaily, mapMeter, mapZone } from "../../../services/mdms";
import type { ZoneDto } from "../../../services/mdms";
import type { SortState } from "../../../shared/types/api";
import type { MeterStatus, Zone } from "../../../shared/types/models";
import { METER_SORTS } from "../../zone/services/meterService";

export interface MeterListParams {
  page: number;
  pageSize: number;
  sort: SortState;
  search: string;
  status: MeterStatus | "";
  zoneId: string; // "" = all zones
}

export const getAllMeters = (p: MeterListParams, signal?: AbortSignal) =>
  getPage(
    "/meters",
    {
      zoneId: p.zoneId,
      status: p.status,
      search: p.search.trim(),
      sort: toSort(p.sort, METER_SORTS),
      page: p.page,
      pageSize: p.pageSize,
    },
    mapMeter,
    signal,
  );

export const getZoneOptions = async (signal?: AbortSignal): Promise<Zone[]> =>
  (await getAll<ZoneDto>("/zones", { sort: "name" }, signal)).map(mapZone);

export interface ZoneConsumptionPoint {
  zone: string;
  kwh: number;
}

// Total kWh of every zone over the last `days` days that have data.
export async function getConsumptionByZone(days: number, signal?: AbortSignal): Promise<ZoneConsumptionPoint[]> {
  const { zones, rows } = await getAllZonesDaily(days, signal);
  const totals = new Map<string, number>();
  for (const row of rows) totals.set(row.zoneId, (totals.get(row.zoneId) ?? 0) + row.totalKwh);
  return zones.map((z) => ({ zone: z.name, kwh: Math.round(totals.get(z.id) ?? 0) }));
}
