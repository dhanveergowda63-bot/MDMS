import { getPage, toSort } from "../../../services/api";
import { mapAlert } from "../../../services/mdms";
import type { AlertDto } from "../../../services/mdms";
import type { SortState } from "../../../shared/types/api";
import type { AlertSeverity, AlertStatus } from "../../../shared/types/models";
import { ALERT_SORTS } from "../../zone/services/alertService";

export interface AlertListParams {
  page: number;
  pageSize: number;
  sort: SortState;
  search: string;
  severity: AlertSeverity | "";
  status: AlertStatus | "";
  zoneId: string; // "" = all zones
}

export const getAllAlerts = (p: AlertListParams, signal?: AbortSignal) =>
  getPage(
    "/alerts",
    {
      zoneId: p.zoneId,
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
