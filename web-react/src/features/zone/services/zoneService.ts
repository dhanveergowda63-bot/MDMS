import { getJson, shiftDate } from "../../../services/api";
import { getLatestDataDate, getZoneDaily, mapZone } from "../../../services/mdms";
import type { ZoneDto } from "../../../services/mdms";
import type { Zone } from "../../../shared/types/models";
import type { ZoneDailyConsumption, ZoneSettings } from "../types/zone";

export const getZone = async (zoneId: string, signal?: AbortSignal): Promise<Zone> =>
  mapZone(await getJson<ZoneDto>(`/zones/${encodeURIComponent(zoneId)}`, undefined, signal));

export const getZoneSettings = async (zoneId: string, signal?: AbortSignal): Promise<ZoneSettings> => {
  const s = await getJson<Omit<ZoneSettings, "id" | "zoneId">>(
    `/zones/${encodeURIComponent(zoneId)}/settings`,
    undefined,
    signal,
  );
  return { ...s, id: zoneId, zoneId };
};

export const getZoneConsumptionInRange = async (
  zoneId: string,
  from: string,
  to: string,
  signal?: AbortSignal,
): Promise<ZoneDailyConsumption[]> =>
  (await getZoneDaily(zoneId, from, to, signal)).map((d) => ({ ...d, id: `${zoneId}-${d.date}`, zoneId }));

// The last `days` days that have data, oldest first.
export async function getLatestZoneConsumption(
  zoneId: string,
  days: number,
  signal?: AbortSignal,
): Promise<ZoneDailyConsumption[]> {
  const to = await getLatestDataDate(signal);
  return getZoneConsumptionInRange(zoneId, shiftDate(to, -(days - 1)), to, signal);
}
