import type { ApiRole, AuthSession, AuthUser } from "./types";

// Token storage: sessionStorage by default (gone when the tab closes), localStorage only
// with "Remember me". Both are readable by scripts on the page, so the token is short-lived
// and the API never trusts anything else from the client.
const KEY = "mdms.session";
const ROLES: ApiRole[] = ["enterprise", "zone_admin", "customer"];

function stores(): Storage[] {
  const list: Storage[] = [];
  try {
    list.push(sessionStorage);
  } catch {
    // Storage blocked (private mode, browser policy).
  }
  try {
    list.push(localStorage);
  } catch {
    // Storage blocked.
  }
  return list;
}

function isAuthUser(value: unknown): value is AuthUser {
  if (typeof value !== "object" || value === null) return false;
  const u = value as Record<string, unknown>;
  return (
    typeof u.id === "string" &&
    typeof u.name === "string" &&
    typeof u.email === "string" &&
    ROLES.includes(u.role as ApiRole) &&
    (typeof u.zoneId === "string" || u.zoneId === null)
  );
}

function isAuthSession(value: unknown): value is AuthSession {
  if (typeof value !== "object" || value === null) return false;
  const s = value as Record<string, unknown>;
  return (
    isAuthUser(s.user) &&
    (typeof s.token === "string" || s.token === null) &&
    typeof s.expiresAt === "string" &&
    !Number.isNaN(Date.parse(s.expiresAt)) &&
    (typeof s.refreshToken === "string" || s.refreshToken === null) &&
    typeof s.refreshExpiresAt === "string" &&
    !Number.isNaN(Date.parse(s.refreshExpiresAt)) &&
    typeof s.idleTimeoutMinutes === "number" &&
    s.idleTimeoutMinutes > 0
  );
}

/** The session is over: its refresh token can no longer be swapped for a new access token. */
export const isExpired = (session: AuthSession): boolean => Date.parse(session.refreshExpiresAt) <= Date.now();

// Swap a little early, so a request never reaches the API with a token that expires on the way.
const ACCESS_TOKEN_MARGIN_MS = 30_000;

/** True when the access token has expired or is about to. */
export const accessTokenExpired = (session: AuthSession): boolean =>
  Date.parse(session.expiresAt) - ACCESS_TOKEN_MARGIN_MS <= Date.now();

/** The stored session, or null when there is none, it is corrupted or it has expired. */
export function loadSession(): AuthSession | null {
  for (const store of stores()) {
    try {
      const raw = store.getItem(KEY);
      if (!raw) continue;
      const parsed: unknown = JSON.parse(raw);
      if (isAuthSession(parsed) && !isExpired(parsed)) return parsed;
      store.removeItem(KEY);
    } catch {
      // Corrupted value: drop it and treat as signed out.
      try {
        store.removeItem(KEY);
      } catch {
        // Ignore.
      }
    }
  }
  return null;
}

export function saveSession(session: AuthSession, remember: boolean): void {
  clearSession();
  try {
    (remember ? localStorage : sessionStorage).setItem(KEY, JSON.stringify(session));
  } catch {
    // Storage blocked: the session lives in memory until the page reloads.
  }
}

/** Rewrites the stored session where it already is (e.g. after the user renamed themselves). */
export function replaceSession(session: AuthSession): void {
  for (const store of stores()) {
    try {
      if (store.getItem(KEY)) {
        store.setItem(KEY, JSON.stringify(session));
        return;
      }
    } catch {
      // Storage blocked: the change lives in memory until the page reloads.
    }
  }
}

/** The storage that holds the current session, or null when signed out. */
export function sessionStore(): Storage | null {
  for (const store of stores()) {
    try {
      if (store.getItem(KEY)) return store;
    } catch {
      // Storage blocked.
    }
  }
  return null;
}

export function clearSession(): void {
  for (const store of stores()) {
    try {
      store.removeItem(KEY);
    } catch {
      // Ignore.
    }
  }
}

/** Bearer token for API calls, or null when signed out or expired. */
export const getAccessToken = (): string | null => loadSession()?.token ?? null;
