import { getAll, getPage, sortFields, toSort } from "../../../services/api";
import type { Params } from "../../../services/api";
import { mapUser } from "../../../services/mdms";
import type { UserDto } from "../../../services/mdms";
import type { SortState } from "../../../shared/types/api";
import type { User } from "../../../shared/types/models";

export type AuditStatus = "Success" | "Failed";

export interface AuditLog {
  id: string;
  timestamp: string;
  userId: string;
  userName: string;
  role: string;
  action: string;
  resource: string;
  status: AuditStatus;
}

export interface AuditLogParams {
  page: number;
  pageSize: number;
  sort: SortState;
  search: string;
  userId: string; // "" = all users
  status: AuditStatus | "";
  from: string; // yyyy-mm-dd or ""
  to: string; // yyyy-mm-dd or ""
}

interface AuditLogDto {
  id: number;
  loggedAt: string;
  userId: number | null;
  userName: string | null;
  role: string | null;
  zoneId: number | null;
  actionType: string;
  resourceType: string;
  resourceId: string | null;
  status: string;
}

const AUDIT_SORTS = sortFields({
  id: "id",
  timestamp: "loggedAt",
  userName: "userName",
  action: "actionType",
  resource: "resourceType",
  status: "status",
});

const mapAuditLog = (l: AuditLogDto): AuditLog => ({
  id: String(l.id),
  timestamp: l.loggedAt,
  userId: l.userId === null ? "" : String(l.userId),
  userName: l.userName ?? "Unknown user",
  role: l.role ?? "",
  action: l.actionType,
  resource: l.resourceId ? `${l.resourceType} ${l.resourceId}` : l.resourceType,
  status: l.status as AuditStatus,
});

// from / to are calendar days in India time, both included (the API does the same).
const filters = (p: Omit<AuditLogParams, "page" | "pageSize">): Params => ({
  userId: p.userId,
  status: p.status,
  from: p.from,
  to: p.to,
  search: p.search.trim(),
  sort: toSort(p.sort, AUDIT_SORTS),
});

export const getAuditLogs = (p: AuditLogParams, signal?: AbortSignal) =>
  getPage("/audit-logs", { ...filters(p), page: p.page, pageSize: p.pageSize }, mapAuditLog, signal);

export const getAllAuditLogs = async (p: Omit<AuditLogParams, "page" | "pageSize">, signal?: AbortSignal) =>
  (await getAll<AuditLogDto>("/audit-logs", filters(p), signal)).map(mapAuditLog);

export async function getAuditUsers(signal?: AbortSignal): Promise<User[]> {
  const [admins, enterprise] = await Promise.all([
    getAll<UserDto>("/users", { role: "zone_admin", sort: "name" }, signal),
    getAll<UserDto>("/users", { role: "enterprise", sort: "name" }, signal),
  ]);
  return [...admins, ...enterprise].map(mapUser).sort((a, b) => a.name.localeCompare(b.name));
}
