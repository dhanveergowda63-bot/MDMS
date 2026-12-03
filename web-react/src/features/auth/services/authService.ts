import { isAxiosError } from "axios";
import API from "../../../services/http";
import { getJson } from "../../../services/api";
import type { PagedResult } from "../../../services/api";
import { mapUser } from "../../../services/mdms";
import type { UserDto } from "../../../services/mdms";
import type { User } from "../../../shared/types/models";
import type { ApiRole, AuthSession } from "../../../shared/auth/types";

/**
 * "api": POST /api/v1/auth/login on the C# backend.
 * "mock": TEMPORARY dev-only login by email against GET /api/v1/users (any password) until the backend
 * login endpoint exists. Production builds always use "api". Set VITE_AUTH_MODE=api in
 * web-react/.env to use the real endpoint in dev.
 */
export const authMode: "api" | "mock" =
  import.meta.env.DEV && import.meta.env.VITE_AUTH_MODE !== "api" ? "mock" : "api";

export type LoginErrorKind = "invalid" | "rate_limited" | "network" | "server";

export class LoginError extends Error {
  readonly kind: LoginErrorKind;

  constructor(kind: LoginErrorKind) {
    super(kind);
    this.kind = kind;
  }
}

// Agreed contract of POST /api/v1/auth/login.
interface LoginResponse {
  token: string;
  expiresAt: string;
  user: { id: number; name: string; email: string; role: ApiRole; zoneId: number | null };
}

const MOCK_SESSION_HOURS = 8;

async function apiLogin(email: string, password: string): Promise<AuthSession> {
  try {
    const { data } = await API.post<LoginResponse>("/api/v1/auth/login", { email, password });
    return {
      token: data.token,
      expiresAt: data.expiresAt,
      user: {
        id: String(data.user.id),
        name: data.user.name,
        email: data.user.email,
        role: data.user.role,
        zoneId: data.user.zoneId === null ? null : String(data.user.zoneId),
      },
    };
  } catch (error) {
    if (!isAxiosError(error) || !error.response) throw new LoginError("network");
    // 401 covers wrong password, unknown email, deactivated and locked accounts alike.
    if (error.response.status === 401 || error.response.status === 400) throw new LoginError("invalid");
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

  return {
    token: null,
    expiresAt: new Date(Date.now() + MOCK_SESSION_HOURS * 3_600_000).toISOString(),
    user: { id: user.id, name: user.name, email: user.email, role: user.role, zoneId: user.zoneId },
  };
}

export function login(email: string, password: string): Promise<AuthSession> {
  const normalized = email.trim().toLowerCase();
  return authMode === "api" ? apiLogin(normalized, password) : mockLogin(normalized);
}
