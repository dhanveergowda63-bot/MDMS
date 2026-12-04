import API from "../../../services/http";
import { V1, getAll, getPage, sortFields, toSort } from "../../../services/api";
import { mapUser } from "../../../services/mdms";
import type { UserDto } from "../../../services/mdms";
import type { SortState } from "../../../shared/types/api";
import type { User, UserStatus } from "../../../shared/types/models";
import { normalizeCustomerPhone } from "../utils/validation";

export interface CustomerListParams {
  page: number;
  pageSize: number;
  sort: SortState;
  search: string;
  status: UserStatus | "";
}

export const USER_SORTS = sortFields({
  id: "id",
  name: "name",
  email: "email",
  phone: "phone",
  role: "role",
  zoneId: "zoneId",
  status: "status",
  meterCount: "meterCount",
  joinedOn: "createdAt",
  createdAt: "createdAt",
});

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

// Every customer of the zone, active or not (CSV import checks emails and owners against them).
export const getAllZoneCustomers = async (zoneId: string, signal?: AbortSignal): Promise<User[]> =>
  (await getAll<UserDto>("/users", { role: "customer", zoneId, sort: "name" }, signal)).map(mapUser);

export const getZoneCustomerOptions = async (zoneId: string, signal?: AbortSignal): Promise<User[]> =>
  (await getAll<UserDto>("/users", { role: "customer", zoneId, status: "Active", sort: "name" }, signal)).map(mapUser);

// ---- writes ----
// Agreed contract: POST /api/v1/users -> 201 UserDto. Creates a customer in the admin's zone
// (zone from the token) and emails the login details. 409 when the email is taken.
export interface CustomerCreateRequest {
  name: string;
  email: string;
  phone: string;
}

export const createCustomer = async (body: CustomerCreateRequest): Promise<User> =>
  mapUser((await API.post<UserDto>(`${V1}/users`, { ...body, phone: normalizeCustomerPhone(body.phone) })).data);

// PUT /api/v1/users/{id}: name, email and phone. A zone admin edits customers of the zone; the
// enterprise edits customers and zone admins. 409 when the email belongs to another user.
export const updateUser = async (id: string, body: CustomerCreateRequest): Promise<User> =>
  mapUser((await API.put<UserDto>(`${V1}/users/${encodeURIComponent(id)}`, body)).data);

// POST /api/v1/users/status: one request for one or many users; all or nothing.
// Zone admin: customers of the zone. Enterprise: customers and zone admins.
export async function setCustomerStatus(userIds: string[], status: "Active" | "Deactivated"): Promise<number> {
  const res = await API.post<{ updated: number }>(`${V1}/users/status`, { userIds: userIds.map(Number), status });
  return res.data.updated;
}
