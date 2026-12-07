import axios from "axios";
import { API_BASE_URL } from "../../services/apiBase";
import { loadSession, replaceSession } from "./session";
import type { ApiRole, AuthSession } from "./types";

/** What POST /api/v1/auth/login and POST /api/v1/auth/refresh return. */
export interface TokenResponse {
  token: string;
  expiresAt: string;
  refreshToken: string;
  refreshExpiresAt: string;
  idleTimeoutMinutes: number;
  user: { id: number; name: string; email: string; role: ApiRole; zoneId: number | null };
}

export function toSession(data: TokenResponse): AuthSession {
  return {
    token: data.token,
    expiresAt: data.expiresAt,
    refreshToken: data.refreshToken,
    refreshExpiresAt: data.refreshExpiresAt,
    idleTimeoutMinutes: data.idleTimeoutMinutes,
    user: {
      id: String(data.user.id),
      name: data.user.name,
      email: data.user.email,
      role: data.user.role,
      zoneId: data.user.zoneId === null ? null : String(data.user.zoneId),
    },
  };
}

// A plain client, not the shared API instance: its interceptors would start another refresh.
const authClient = axios.create({ baseURL: API_BASE_URL, headers: { "Content-Type": "application/json" } });

let inFlight: Promise<AuthSession | null> | null = null;

/**
 * Swaps the refresh token for a new token pair and stores it. One swap at a time, also across
 * tabs: the API treats a second use of the same refresh token as theft and ends the session.
 * `staleToken` is the access token the caller has; if the stored one differs, another request
 * or tab has already swapped it and that result is used.
 * Resolves to null when the session is over; rejects on network or server errors.
 */
export function refreshSession(staleToken: string | null): Promise<AuthSession | null> {
  inFlight ??= withRefreshLock(() => swap(staleToken)).finally(() => {
    inFlight = null;
  });
  return inFlight;
}

async function swap(staleToken: string | null): Promise<AuthSession | null> {
  const current = loadSession();
  if (!current?.refreshToken) return null;
  if (current.token !== staleToken) return current;
  try {
    const { data } = await authClient.post<TokenResponse>("/api/v1/auth/refresh", {
      refreshToken: current.refreshToken,
    });
    const next = toSession(data);
    replaceSession(next);
    return next;
  } catch (error) {
    // 401: the session is over. Anything else (offline, 429, 5xx): keep it and let a later request retry.
    if (axios.isAxiosError(error) && error.response?.status === 401) return null;
    throw error;
  }
}

// Tabs that share a remembered (localStorage) session take turns; inside the lock the
// session is read again, so the second tab sees the first tab's new tokens.
function withRefreshLock<T>(work: () => Promise<T>): Promise<T> {
  return "locks" in navigator ? navigator.locks.request("mdms-token-refresh", work) : work();
}

/** Ends the session on the server as well. Best effort: signing out locally never waits for it. */
export function revokeSession(refreshToken: string | null): void {
  if (!refreshToken) return;
  authClient.post("/api/v1/auth/logout", { refreshToken }).catch(() => {
    // Offline or API down: the token still expires on its own.
  });
}
