import { getAll, getPage, sortFields, toSort, V1 } from "../../../services/api";
import API from "../../../services/http";
import { mapAlert } from "../../../services/mdms";
import type { AlertDto, MeterDto } from "../../../services/mdms";
import type { SortState } from "../../../shared/types/api";
import type { AlertSeverity, AlertStatus } from "../../../shared/types/models";

export interface AlertListParams {
  page: number;
  pageSize: number;
  sort: SortState;
  search: string;
  severity: AlertSeverity | "";
  status: AlertStatus | "Unresolved" | "";
  type: string;
  meterId: string;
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
      status: p.status === "Unresolved" ? undefined : p.status,
      unresolved: p.status === "Unresolved" ? true : undefined,
      type: p.type,
      meterId: p.meterId,
      search: p.search.trim(),
      sort: toSort(p.sort, ALERT_SORTS),
      page: p.page,
      pageSize: p.pageSize,
    },
    (a: AlertDto) => mapAlert(a),
    signal,
  );

export const getAlertMeterOptions = async (zoneId: string, signal: AbortSignal) =>
  (await getAll<MeterDto>("/meters", { zoneId, sort: "meterNumber" }, signal))
    .map((meter) => ({ value: String(meter.id), label: meter.meterNumber }));

// The API scopes customer alert reads to meters owned by the signed-in customer.
export const getCustomerMeterAlerts = (page: number, pageSize: number, signal: AbortSignal) =>
  getPage("/alerts", { page, pageSize, sort: "-createdAt" }, mapAlert, signal);

export type AlertTransition = "acknowledge" | "resolve";

export function canTransition(status: AlertStatus, transition: AlertTransition) {
  return status === "Open" || (status === "Acknowledged" && transition === "resolve");
}

export function validateAlertNote(transition: AlertTransition, note: string) {
  if (transition === "resolve" && !note.trim()) return "Enter a resolution note.";
  if (note.trim().length > 500) return "Enter a note of at most 500 characters.";
}

export async function changeAlertStatus(id: string, transition: AlertTransition, note: string) {
  const error = validateAlertNote(transition, note);
  if (error) throw new Error(error);
  await API.post(`${V1}/alerts/${encodeURIComponent(id)}/${transition}`, { note: note.trim() || null });
}
