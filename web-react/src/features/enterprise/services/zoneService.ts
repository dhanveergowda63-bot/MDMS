import { getJson, getPage, sortFields, toSort } from "../../../services/api";
import { mapZone } from "../../../services/mdms";
import type { ZoneDto } from "../../../services/mdms";
import type { ListQuery } from "../../../services/query";
import type { Paginated, SortState } from "../../../shared/types/api";
import type { Zone } from "../../../shared/types/models";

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
