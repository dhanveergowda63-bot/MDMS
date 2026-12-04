import { getAll, getCount, getPage, sortFields, toSort } from "../../../services/api";
import { mapAlert } from "../../../services/mdms";
import type { AlertDto } from "../../../services/mdms";
import type { SortState } from "../../../shared/types/api";
import type { AlertSeverity, AlertStatus } from "../../../shared/types/models";

export interface AlertListParams {
  page: number;
  pageSize: number;
  sort: SortState;
  search: string;
  severity: AlertSeverity | "";
  status: AlertStatus | "";
}

export const ALERT_SORTS = sortFields({
  id: "id",
  meterId: "meterNumber",
  type: "type",
  severity: "severity",
  status: "status",
  zoneName: "zoneName",
  createdAt: "createdAt",
});

export const getZoneAlerts = (zoneId: string, p: AlertListParams, signal?: AbortSignal) =>
  getPage(
    "/alerts",
    {
      zoneId,
      severity: p.severity,
      status: p.status,
      search: p.search.trim(),
      sort: toSort(p.sort, ALERT_SORTS),
      page: p.page,
      pageSize: p.pageSize,
    },
    (a: AlertDto) => mapAlert(a),
    signal,
  );

// Open and Acknowledged alerts.
export const countPendingAlerts = (zoneId: string, signal?: AbortSignal) =>
  getCount("/alerts", { zoneId, unresolved: true }, signal);

export const getUnresolvedZoneAlerts = async (zoneId: string, signal: AbortSignal) =>
  (await getAll<AlertDto>("/alerts", { zoneId, unresolved: true, sort: "id" }, signal)).map(mapAlert);
