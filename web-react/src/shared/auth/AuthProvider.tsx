import { useCallback, useEffect, useMemo, useState } from "react";
import type { ReactNode } from "react";
import { setUnauthorizedHandler } from "../../services/http";
import { login as loginRequest } from "../../features/auth/services/authService";
import { AuthContext } from "./auth-context";
import type { AuthContextValue } from "./auth-context";
import { revokeSession } from "./refresh";
import { clearSession, loadSession, replaceSession, saveSession } from "./session";
import type { AuthSession } from "./types";

// setTimeout cannot wait longer than this.
const MAX_TIMEOUT_MS = 2 ** 31 - 1;

export default function AuthProvider({ children }: { children: ReactNode }) {
  const [session, setSession] = useState<AuthSession | null>(() => loadSession());
  const [signedOutByUser, setSignedOutByUser] = useState(false);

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
    setSignedOutByUser(false);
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
    () => ({ user: session?.user ?? null, signedOutByUser, login, logout, updateUser }),
    [session, signedOutByUser, login, logout, updateUser],
  );

  return <AuthContext.Provider value={value}>{children}</AuthContext.Provider>;
}
