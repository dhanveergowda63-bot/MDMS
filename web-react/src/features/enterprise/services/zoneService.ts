import API from "../../../services/http";
import { V1, getJson, getPage, putJson, sortFields, toSort } from "../../../services/api";
import { mapZone } from "../../../services/mdms";
import type { ZoneDto } from "../../../services/mdms";
import type { ListQuery } from "../../../services/query";
import type { Paginated, SortState } from "../../../shared/types/api";
import type { Zone } from "../../../shared/types/models";
import { refreshZones } from "./zoneRefresh";

const ZONE_SORTS = sortFields({
  id: "id",
  name: "name",
  adminName: "adminName",
  location: "location",
  status: "status",
  totalMeters: "totalMeters",
  totalUsers: "totalUsers",
});

// The page builds a JSON-Server-style query; only what the API supports is sent.
export const getZones = (query: ListQuery, signal?: AbortSignal): Promise<Paginated<Zone>> =>
  getPage(
    "/zones",
    {
      status: query.where?.status?.eq as string | undefined,
      search: query.search?.term.trim(),
      sort: toSort(query.sort as SortState | undefined, ZONE_SORTS),
      page: query.page,
      pageSize: query.perPage,
    },
    mapZone,
    signal,
  );

export const getZoneById = async (zoneId: string, signal?: AbortSignal): Promise<Zone> =>
  mapZone(await getJson<ZoneDto>(`/zones/${encodeURIComponent(zoneId)}`, undefined, signal));

// ---- writes (enterprise only) ----
export interface ZoneDetailsRequest {
  name: string;
  location: string;
  pincode: string;
  description: string;
  latitude: number;
  longitude: number;
}

// The new zone admin gets a "set your password" email.
export interface CreateZoneRequest extends ZoneDetailsRequest {
  adminName: string;
  adminEmail: string;
  adminPhone: string;
}

// POST /api/v1/zones -> 201 ZoneDto. 409 when the zone name or the admin email is taken.
export async function createZone(body: CreateZoneRequest): Promise<Zone> {
  const zone = mapZone((await API.post<ZoneDto>(`${V1}/zones`, body)).data);
  refreshZones();
  return zone;
}

// PUT /api/v1/zones/{id} -> ZoneDto. 409 when the name belongs to another zone.
export async function updateZone(id: string, body: ZoneDetailsRequest): Promise<Zone> {
  const zone = mapZone(await putJson<ZoneDto>(`/zones/${encodeURIComponent(id)}`, body));
  refreshZones();
  return zone;
}

export async function deleteZone(id: string): Promise<void> {
  await API.delete(`${V1}/zones/${encodeURIComponent(id)}`);
  refreshZones();
}

// POST /api/v1/zones/status: all or nothing. Meters and users keep their own status.
export async function setZoneStatus(zoneIds: string[], status: "Active" | "Deactivated"): Promise<number> {
  const res = await API.post<{ updated: number }>(`${V1}/zones/status`, { zoneIds: zoneIds.map(Number), status });
  refreshZones();
  return res.data.updated;
}


export interface ZoneImpact {
  activeMeters: number;
  activeCustomers: number;
}

// What a deactivation would affect, for the confirm dialog.
export const getZoneImpact = (id: string, signal?: AbortSignal): Promise<ZoneImpact> =>
  getJson<ZoneImpact>(`/zones/${encodeURIComponent(id)}/impact`, undefined, signal);
