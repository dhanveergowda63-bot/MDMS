import { menuConfig } from "../layout/menuConfig";
import type { AppRole } from "../layout/menuConfig";

// Role values used by the API (same as users.role in the database).
export type ApiRole = "enterprise" | "zone_admin" | "customer";

export interface AuthUser {
  id: string;
  name: string;
  email: string;
  role: ApiRole;
  zoneId: string | null; // null for enterprise
}

export interface AuthSession {
  user: AuthUser;
  token: string | null; // null only in the dev mock login (no API yet)
  expiresAt: string; // ISO date, end of the access token
  refreshToken: string | null; // null only in the dev mock login
  refreshExpiresAt: string; // ISO date, after this the session cannot be renewed
  idleTimeoutMinutes: number; // Enterprise auto-logout: sign out after this long without activity
}

// Role area of the app (URL prefix and sidebar) for each API role.
export const appRoleOf: Record<ApiRole, AppRole> = {
  customer: "user",
  zone_admin: "zone",
  enterprise: "enterprise",
};

export const homePath = (role: ApiRole): string => menuConfig[appRoleOf[role]][0].to;
