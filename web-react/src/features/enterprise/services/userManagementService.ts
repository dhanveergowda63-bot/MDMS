import { eq, fetchCount, fetchPage } from "../../../services/query";
import type { SortState } from "../../../shared/types/api";
import type { User, UserRole, UserStatus } from "../../../shared/types/models";

export interface UserListParams {
  roles: UserRole[];
  page: number;
  pageSize: number;
  sort: SortState;
  search: string;
  status: UserStatus | "";
  zoneId: string; // "" = all zones
}

// Users of the given roles across all zones, filtered, sorted and paged on the server.
export const getUsersByRole = (p: UserListParams, signal?: AbortSignal) =>
  fetchPage<User>(
    "/users",
    {
      page: p.page,
      perPage: p.pageSize,
      sort: p.sort,
      where: {
        role: { in: p.roles },
        status: eq(p.status),
        zoneId: eq(p.zoneId),
      },
      search: { term: p.search, fields: ["id", "name", "email", "phone"] },
    },
    signal,
  );

export interface UserSplit {
  active: number;
  deactivated: number;
}

// Users at the end of `year`: joined by then, and whether they had been deactivated by then 
export async function getUserSplit(
  year: number,
  signal?: AbortSignal,
): Promise<UserSplit> {
  const end = `${year}-12-31`;
  const [joined, deactivated] = await Promise.all([
    fetchCount("/users", { joinedOn: { lte: end } }, signal),
    // Active users have deactivatedAt = null, which never matches "on or before".
    fetchCount("/users", { deactivatedAt: { lte: end } }, signal),
  ]);
  return { active: joined - deactivated, deactivated };
}
