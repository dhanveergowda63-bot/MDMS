import { getJson, putJson, shiftDate } from "../../../services/api";
import { getLatestDataDate, getZoneDaily, mapZone } from "../../../services/mdms";
import type { ZoneDto } from "../../../services/mdms";
import type { Zone } from "../../../shared/types/models";
import type { SettingsFormValues, ZoneDailyConsumption, ZoneSettings } from "../types/zone";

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

// PUT /api/v1/zones/{zoneId}/settings. The form keeps numbers as text, so they are converted here.
export const saveZoneSettings = async (zoneId: string, v: SettingsFormValues): Promise<ZoneSettings> => {
  const s = await putJson<Omit<ZoneSettings, "id" | "zoneId">>(`/zones/${encodeURIComponent(zoneId)}/settings`, {
    highConsumptionKwh: Number(v.highConsumptionKwh),
    lowConsumptionKwh: Number(v.lowConsumptionKwh),
    abnormalReadingsPerDay: Number(v.abnormalReadingsPerDay),
    inactiveMeterHours: Number(v.inactiveMeterHours),
    email: v.email,
    sms: v.sms,
    inApp: v.inApp,
  });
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
  const to = await getLatestDataDate();
  return getZoneConsumptionInRange(zoneId, shiftDate(to, -(days - 1)), to, signal);
}
