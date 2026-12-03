import { getAll, getPage, toSort } from "../../../services/api";
import { mapUser } from "../../../services/mdms";
import type { UserDto } from "../../../services/mdms";
import type { SortState } from "../../../shared/types/api";
import type { User, UserStatus } from "../../../shared/types/models";

export interface CustomerListParams {
  page: number;
  pageSize: number;
  sort: SortState;
  search: string;
  status: UserStatus | "";
}

export const USER_SORTS = { name: "name", "-joinedOn": "-createdAt", "-createdAt": "-createdAt" };

export const getZoneCustomers = (zoneId: string, p: CustomerListParams, signal?: AbortSignal) =>
  getPage(
    "/users",
    {
      role: "customer",
      zoneId,
      status: p.status,
      search: p.search.trim(),
      sort: toSort(p.sort, USER_SORTS),
      page: p.page,
      pageSize: p.pageSize,
    },
    mapUser,
    signal,
  );

export const getZoneCustomerOptions = async (zoneId: string, signal?: AbortSignal): Promise<User[]> =>
  (await getAll<UserDto>("/users", { role: "customer", zoneId, status: "Active", sort: "name" }, signal)).map(mapUser);
