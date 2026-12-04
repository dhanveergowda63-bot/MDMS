import { getCount, getJson } from "../../../services/api";
import type { PagedResult } from "../../../services/api";
import { mapAlert } from "../../../services/mdms";
import type { AlertDto } from "../../../services/mdms";
import type { Alert } from "../../../shared/types/models";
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
