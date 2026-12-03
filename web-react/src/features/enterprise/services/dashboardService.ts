import { getCount, getJson } from "../../../services/api";
import type { PagedResult } from "../../../services/api";
import { mapAlert } from "../../../services/mdms";
import type { AlertDto } from "../../../services/mdms";
import type { Alert } from "../../../shared/types/models";
import { getConsumptionByZone } from "./meterManagementService";
import type { ZoneConsumptionPoint } from "./meterManagementService";

export const countZones = (signal?: AbortSignal) => getCount("/zones", {}, signal);

export const countAllMeters = (signal?: AbortSignal) => getCount("/meters", {}, signal);

// Critical alerts that are Open or Acknowledged.
export const countCriticalAlerts = (signal?: AbortSignal) =>
  getCount("/alerts", { severity: "Critical", unresolved: true }, signal);

export const getRecentCriticalAlerts = async (limit: number, signal?: AbortSignal): Promise<Alert[]> =>
  (
    await getJson<PagedResult<AlertDto>>(
      "/alerts",
      { severity: "Critical", unresolved: true, sort: "-createdAt", pageSize: limit },
      signal,
    )
  ).items.map(mapAlert);

export async function getAverageDailyByZone(days: number, signal?: AbortSignal): Promise<ZoneConsumptionPoint[]> {
  const totals = await getConsumptionByZone(days, signal);
  return totals.map((t) => ({ zone: t.zone, kwh: Math.round((t.kwh / days) * 10) / 10 }));
}
