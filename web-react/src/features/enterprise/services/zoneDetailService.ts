import { getCount } from "../../../services/api";
import type { SortState } from "../../../shared/types/api";
import type { MeterStatus, UserStatus } from "../../../shared/types/models";
import { getZoneCustomers } from "../../zone/services/customerService";
import { getZoneMeters } from "../../zone/services/meterService";

export interface ZoneListParams<S extends string> {
  page: number;
  pageSize: number;
  sort: SortState;
  search: string;
  status: S | "";
}

export const getMetersOfZone = (zoneId: string, p: ZoneListParams<MeterStatus>, signal?: AbortSignal) =>
  getZoneMeters(zoneId, p, signal);

export const getCustomersOfZone = (zoneId: string, p: ZoneListParams<UserStatus>, signal?: AbortSignal) =>
  getZoneCustomers(zoneId, p, signal);

export const countMetersOfZone = (zoneId: string, status?: MeterStatus, signal?: AbortSignal) =>
  getCount("/meters", { zoneId, status }, signal);

export const countOpenAlertsOfZone = (zoneId: string, signal?: AbortSignal) =>
  getCount("/alerts", { zoneId, status: "Open" }, signal);
