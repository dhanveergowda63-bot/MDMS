import { getAll, getJson, getPage, toPaginated, toSort } from "../../../services/api";
import { mapUser } from "../../../services/mdms";
import type { UserDto } from "../../../services/mdms";
import type { Paginated, SortState } from "../../../shared/types/api";
import type { User, UserRole, UserStatus } from "../../../shared/types/models";
import { USER_SORTS } from "../../zone/services/customerService";

export interface UserListParams {
  roles: UserRole[];
  page: number;
  pageSize: number;
  sort: SortState;
  search: string;
  status: UserStatus | "";
  zoneId: string; // "" = all zones
}

export async function getUsersByRole(p: UserListParams, signal?: AbortSignal): Promise<Paginated<User>> {
  const filters = { status: p.status, zoneId: p.zoneId, search: p.search.trim() };

  // The API filters by one role; the admins tab needs two, and there are only a few admins,
  // so they are loaded in full and paged here.
  if (p.roles.length > 1) {
    const lists = await Promise.all(p.roles.map((role) => getAll<UserDto>("/users", { ...filters, role }, signal)));
    const key = p.sort.field as keyof User;
    const dir = p.sort.direction === "desc" ? -1 : 1;
    const rows = lists
      .flat()
      .map(mapUser)
      .sort((a, b) => String(a[key] ?? "").localeCompare(String(b[key] ?? ""), undefined, { numeric: true }) * dir);
    const start = (p.page - 1) * p.pageSize;
    return toPaginated(
      { items: rows.slice(start, start + p.pageSize), page: p.page, pageSize: p.pageSize, totalCount: rows.length },
      (u) => u,
    );
  }

  return getPage(
    "/users",
    { ...filters, role: p.roles[0], sort: toSort(p.sort, USER_SORTS), page: p.page, pageSize: p.pageSize },
    mapUser,
    signal,
  );
}

export interface UserSplit {
  active: number;
  deactivated: number;
}

export const getUserSplit = (year: number, signal?: AbortSignal) =>
  getJson<UserSplit>("/users/stats", { year }, signal);
