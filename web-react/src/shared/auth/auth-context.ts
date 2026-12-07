import { createContext, useContext } from "react";
import type { AuthSession, AuthUser } from "./types";

export interface AuthContextValue {
  user: AuthUser | null;
  // True after the user pressed Logout (vs. an expired or rejected token).
  signedOutByUser: boolean;
  // Minutes of inactivity that ended the session (Enterprise auto-logout), else null.
  idleTimeout: number | null;
  login: (email: string, password: string, remember: boolean) => Promise<AuthSession>;
  logout: () => void;
  // Keeps the header in step after the user edits their own profile.
  updateUser: (changes: Pick<AuthUser, "name">) => void;
}

export const AuthContext = createContext<AuthContextValue | null>(null);

export function useAuth(): AuthContextValue {
  const ctx = useContext(AuthContext);
  if (!ctx) throw new Error("useAuth must be used inside AuthProvider");
  return ctx;
}

/** The signed-in user, for components that only render behind RequireAuth. */
export function useCurrentUser(): AuthUser {
  const { user } = useAuth();
  if (!user) throw new Error("useCurrentUser needs a signed-in user (wrap the route in RequireAuth)");
  return user;
}
