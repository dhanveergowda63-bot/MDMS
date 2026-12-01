import { useCallback, useEffect, useMemo, useState } from "react";
import type { ReactNode } from "react";
import { setUnauthorizedHandler } from "../../services/http";
import { authMode, login as loginRequest } from "../../features/auth/services/authService";
import { setZoneDemoAccount } from "../session/demoAccounts";
import { AuthContext } from "./auth-context";
import type { AuthContextValue } from "./auth-context";
import { clearSession, loadSession, saveSession } from "./session";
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

  const logout = useCallback(() => {
    setSignedOutByUser(true);
    endSession();
  }, [endSession]);

  const login = useCallback(async (email: string, password: string, remember: boolean) => {
    const next = await loginRequest(email, password);
    saveSession(next, remember);
    // TEMPORARY: zone pages still read the zone from the demo account (Phase 1).
    if (authMode === "mock" && next.user.role === "zone_admin") {
      setZoneDemoAccount({
        userId: next.user.id,
        name: next.user.name,
        email: next.user.email,
        zoneId: next.user.zoneId,
      });
    }
    setSignedOutByUser(false);
    setSession(next);
    return next;
  }, []);

  // Sign out when the token expires; RequireAuth then sends the user to Login.
  useEffect(() => {
    if (!session) return;
    const ms = Math.min(Math.max(Date.parse(session.expiresAt) - Date.now(), 0), MAX_TIMEOUT_MS);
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
    () => ({ user: session?.user ?? null, signedOutByUser, login, logout }),
    [session, signedOutByUser, login, logout],
  );

  return <AuthContext.Provider value={value}>{children}</AuthContext.Provider>;
}
