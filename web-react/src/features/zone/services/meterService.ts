import API from "../../../services/http";
import { V1, getAll, getPage, shiftDate, sortFields, toSort } from "../../../services/api";
import { getMeterByNumber, getMeterDailyReadings, mapMeter, meterLastDate, resolveMeterId } from "../../../services/mdms";
import type { MeterDto } from "../../../services/mdms";
import type { SortState } from "../../../shared/types/api";
import type { Meter, MeterReading, MeterStatus } from "../../../shared/types/models";

export interface MeterListParams {
  page: number;
  pageSize: number;
  sort: SortState;
  search: string;
  status: MeterStatus | "";
}

// React shows the meter number as the meter id.
export const METER_SORTS = sortFields({
  id: "meterNumber",
  ownerName: "ownerName",
  zoneName: "zoneName",
  tariffCategory: "tariffCategory",
  status: "status",
  lastReadingKwh: "lastReadingKwh",
  lastReadingAt: "lastReadingAt",
});

export const getZoneMeters = (zoneId: string, p: MeterListParams, signal?: AbortSignal) =>
  getPage(
    "/meters",
    {
      zoneId,
      status: p.status,
      search: p.search.trim(),
      sort: toSort(p.sort, METER_SORTS),
      page: p.page,
      pageSize: p.pageSize,
    },
    mapMeter,
    signal,
  );

export const getAllZoneMeters = async (
  zoneId: string,
  p: Pick<MeterListParams, "sort" | "search" | "status">,
  signal?: AbortSignal,
): Promise<Meter[]> =>
  (
    await getAll<MeterDto>(
      "/meters",
      { zoneId, status: p.status, search: p.search.trim(), sort: toSort(p.sort, METER_SORTS) },
      signal,
    )
  ).map(mapMeter);

export const getMeter = (meterId: string, signal?: AbortSignal) => getMeterByNumber(meterId, signal);

export const getMetersByOwner = async (ownerId: string, signal?: AbortSignal): Promise<Meter[]> =>
  (await getAll<MeterDto>("/meters", { ownerId, sort: "meterNumber" }, signal)).map(mapMeter);

export const getZoneActiveMeters = async (zoneId: string, signal?: AbortSignal): Promise<Meter[]> =>
  (await getAll<MeterDto>("/meters", { zoneId, status: "Active", sort: "meterNumber" }, signal)).map(mapMeter);

// One bounded archive for the readings table. The live feed supplies newer daily totals.
export async function getMeterReadingHistory(meter: Meter, signal: AbortSignal): Promise<MeterReading[]> {
  const last = meterLastDate(meter);
  if (!last) return [];
  const twoYearsBack = shiftDate(last, -730);
  const from = meter.installedDate > twoYearsBack ? meter.installedDate : twoYearsBack;
  return getMeterDailyReadings(meter.id, from, last, signal, meter.zoneId, meter.lastReadingAt ?? undefined);
}

export const getMeterReadingsInRange = (meterId: string, from: string, to: string, signal?: AbortSignal) =>
  getMeterDailyReadings(meterId, from, to, signal);

// ---- writes ----
// Agreed contract: POST /api/v1/meters -> 201 MeterDto; 409 when the meter number exists,
// 400 when the owner is not an active customer of the admin's zone.
export interface MeterCreateRequest {
  meterNumber: string;
  ownerId: number;
  address: string;
  tariffCategory: string;
  installedOn: string; // YYYY-MM-DD
  // Optional for the API (CSV import has none); both or neither.
  latitude?: number | null;
  longitude?: number | null;
}

export const createMeter = async (body: MeterCreateRequest): Promise<Meter> =>
  mapMeter((await API.post<MeterDto>(`${V1}/meters`, body)).data);

// POST /api/v1/meters/status: one request for one or many meters of the zone; all or nothing.
export async function setMeterStatus(meterNumbers: string[], status: "Active" | "Deactivated"): Promise<number> {
  const meterIds = await Promise.all(meterNumbers.map((n) => resolveMeterId(n)));
  const res = await API.post<{ updated: number }>(`${V1}/meters/status`, { meterIds, status });
  return res.data.updated;
}

// Updates replace the coordinate pair. Callers must send the existing pair when editing other fields.
type MeterUpdateRequest = Omit<MeterCreateRequest, "meterNumber" | "latitude" | "longitude"> & {
  latitude: number | null;
  longitude: number | null;
};

export async function updateMeter(meterNumber: string, body: MeterUpdateRequest): Promise<Meter> {
  const id = await resolveMeterId(meterNumber);
  return mapMeter((await API.put<MeterDto>(`${V1}/meters/${id}`, body)).data);
}
