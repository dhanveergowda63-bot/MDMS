import { isAxiosError } from "axios";
import API from "../../../services/http";
import { getJson } from "../../../services/api";
import type { PagedResult } from "../../../services/api";
import { mapUser } from "../../../services/mdms";
import type { UserDto } from "../../../services/mdms";
import type { User } from "../../../shared/types/models";
import { toSession } from "../../../shared/auth/refresh";
import type { TokenResponse } from "../../../shared/auth/refresh";
import type { AuthSession } from "../../../shared/auth/types";

/**
 * "api" (default): POST /api/v1/auth/login on the C# backend.
 * "mock": dev-only login by email via GET /api/v1/users, any password. Only when
 * VITE_AUTH_MODE=mock is set in web-react/.env.local; production builds always use "api".
 */
export const authMode: "api" | "mock" =
  import.meta.env.DEV && import.meta.env.VITE_AUTH_MODE === "mock" ? "mock" : "api";

export type LoginErrorKind = "invalid" | "rate_limited" | "network" | "server";

export class LoginError extends Error {
  readonly kind: LoginErrorKind;
  // The API's own reason (unknown email, deactivated, locked, wrong password), when it gives one.
  readonly reason?: string;

  constructor(kind: LoginErrorKind, reason?: string) {
    super(kind);
    this.kind = kind;
    this.reason = reason;
  }
}

const MOCK_SESSION_HOURS = 8;

async function apiLogin(email: string, password: string): Promise<AuthSession> {
  try {
    const { data } = await API.post<TokenResponse>("/api/v1/auth/login", { email, password });
    return toSession(data);
  } catch (error) {
    if (!isAxiosError(error) || !error.response) throw new LoginError("network");
    // 401 says why in its title: unknown email, deactivated, locked or wrong password.
    if (error.response.status === 401 || error.response.status === 400) {
      const title = (error.response.data as { title?: string } | undefined)?.title;
      throw new LoginError("invalid", error.response.status === 401 ? title : undefined);
    }
    if (error.response.status === 429) throw new LoginError("rate_limited");
    throw new LoginError("server");
  }
}

async function mockLogin(email: string): Promise<AuthSession> {
  let user: User | undefined;
  try {
    // Search matches parts of names and emails, so the exact email is picked here.
    const res = await getJson<PagedResult<UserDto>>("/users", { search: email, pageSize: 20 });
    user = res.items.map(mapUser).find((u) => u.email === email);
  } catch {
    throw new LoginError("network");
  }
  if (!user || user.status !== "Active") throw new LoginError("invalid");

  const expiresAt = new Date(Date.now() + MOCK_SESSION_HOURS * 3_600_000).toISOString();
  return {
    token: null,
    expiresAt,
    refreshToken: null,
    refreshExpiresAt: expiresAt,
    idleTimeoutMinutes: 30,
    user: { id: user.id, name: user.name, email: user.email, role: user.role, zoneId: user.zoneId },
  };
}

export function login(email: string, password: string): Promise<AuthSession> {
  const normalized = email.trim().toLowerCase();
  return authMode === "api" ? apiLogin(normalized, password) : mockLogin(normalized);
}
