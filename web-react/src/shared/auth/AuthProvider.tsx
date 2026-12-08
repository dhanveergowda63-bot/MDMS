import { useCallback, useEffect, useMemo, useState } from "react";
import type { ReactNode } from "react";
import { setUnauthorizedHandler } from "../../services/http";
import { login as loginRequest } from "../../features/auth/services/authService";
import { AuthContext } from "./auth-context";
import type { AuthContextValue } from "./auth-context";
import { isIdle, lastActivity, markActivity } from "./idle";
import { revokeSession } from "./refresh";
import { clearSession, loadSession, replaceSession, saveSession } from "./session";
import type { AuthSession } from "./types";

// setTimeout cannot wait longer than this.
const MAX_TIMEOUT_MS = 2 ** 31 - 1;

// What counts as the user being there. Captured on window, so scrolls inside panels count too.
const ACTIVITY_EVENTS = ["pointerdown", "pointermove", "keydown", "wheel", "touchstart", "scroll"] as const;
const IDLE_CHECK_MS = 15_000;

export default function AuthProvider({ children }: { children: ReactNode }) {
  const [session, setSession] = useState<AuthSession | null>(() => loadSession());
  const [signedOutByUser, setSignedOutByUser] = useState(false);
  const [idleTimeout, setIdleTimeout] = useState<number | null>(null);

  // Expired or rejected token: RequireAuth sends the user to Login and back afterwards.
  const endSession = useCallback(() => {
    clearSession();
    setSession(null);
  }, []);

  // Logout also ends the session on the server, so its refresh token cannot be used again.
  const logout = useCallback(() => {
    revokeSession(loadSession()?.refreshToken ?? null);
    setSignedOutByUser(true);
    endSession();
  }, [endSession]);

  const login = useCallback(async (email: string, password: string, remember: boolean) => {
    const next = await loginRequest(email, password);
    saveSession(next, remember);
    markActivity(true); // a value left from an earlier session must not count
    setSignedOutByUser(false);
    setIdleTimeout(null);
    setSession(next);
    return next;
  }, []);

  const updateUser = useCallback((changes: Pick<AuthSession["user"], "name">) => {
    setSession((current) => {
      if (!current) return current;
      const next = { ...current, user: { ...current.user, ...changes } };
      replaceSession(next);
      return next;
    });
  }, []);

  // Sign out when the session can no longer be renewed; RequireAuth then sends the user to Login.
  // The short-lived access token is swapped by the API client (services/http.ts) as needed.
  useEffect(() => {
    if (!session) return;
    const ms = Math.min(Math.max(Date.parse(session.refreshExpiresAt) - Date.now(), 0), MAX_TIMEOUT_MS);
    const id = window.setTimeout(endSession, ms);
    return () => window.clearTimeout(id);
  }, [session, endSession]);

  // Enterprise auto-logout: no pointer, key or scroll activity for idleTimeoutMinutes ends the
  // session (also on the server) and RequireAuth shows Session expired. The API enforces a
  // looser limit on its own: a refresh token left unused that long no longer works.
  const idleMinutes = session?.idleTimeoutMinutes ?? null;
  useEffect(() => {
    if (idleMinutes === null) return;
    const limitMs = idleMinutes * 60_000;
    const expire = () => {
      revokeSession(loadSession()?.refreshToken ?? null);
      setIdleTimeout(idleMinutes);
      endSession();
    };
    // Checked before recording, so the first move after a long sleep cannot save the session.
    const check = () => {
      if (!isIdle(limitMs)) return false;
      expire();
      return true;
    };
    let handledAt = 0;
    const onActivity = () => {
      const now = Date.now();
      if (now - handledAt < 1_000) return; // pointermove fires many times a second
      handledAt = now;
      if (!check()) markActivity();
    };
    const onVisible = () => {
      if (document.visibilityState === "visible") check();
    };

    if (lastActivity() === 0) markActivity(true);
    if (check()) return;
    ACTIVITY_EVENTS.forEach((type) => window.addEventListener(type, onActivity, { capture: true, passive: true }));
    document.addEventListener("visibilitychange", onVisible);
    const id = window.setInterval(check, IDLE_CHECK_MS);
    return () => {
      ACTIVITY_EVENTS.forEach((type) => window.removeEventListener(type, onActivity, { capture: true }));
      document.removeEventListener("visibilitychange", onVisible);
      window.clearInterval(id);
    };
  }, [idleMinutes, endSession]);

  // Any 401 from the API signs the user out.
  useEffect(() => {
    setUnauthorizedHandler(endSession);
    return () => setUnauthorizedHandler(null);
  }, [endSession]);

  // A remembered (localStorage) session signed out or changed in another tab is picked up here.
  useEffect(() => {
    const onStorage = () => setSession(loadSession());
    window.addEventListener("storage", onStorage);
    return () => window.removeEventListener("storage", onStorage);
  }, []);

  const value = useMemo<AuthContextValue>(
    () => ({ user: session?.user ?? null, signedOutByUser, idleTimeout, login, logout, updateUser }),
    [session, signedOutByUser, idleTimeout, login, logout, updateUser],
  );

  return <AuthContext.Provider value={value}>{children}</AuthContext.Provider>;
}
