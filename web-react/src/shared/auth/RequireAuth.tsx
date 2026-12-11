import type { ReactNode } from "react";
import { Navigate, useLocation } from "react-router-dom";
import { useAuth } from "./auth-context";
import { loginPathFor } from "./redirect";
import { homePath } from "./types";
import type { ApiRole } from "./types";

interface RequireAuthProps {
  // Omit to allow every signed-in role.
  roles?: ApiRole[];
  children: ReactNode;
}

/**
 * Route guard: signed-out users go to Login (and come back afterwards),
 * signed-in users with the wrong role go to Access denied.
 * The API enforces the same rules; this only keeps the UI consistent.
 */
export default function RequireAuth({ roles, children }: RequireAuthProps) {
  const { user, signedOutByUser, idleTimeout } = useAuth();
  const location = useLocation();

  if (!user) {
    // After Logout there is nothing to come back to.
    if (signedOutByUser) return <Navigate to="/login" replace />;
    if (idleTimeout !== null) {
      const returnTo = encodeURIComponent(location.pathname + location.search);
      return <Navigate to={`/session-expired?returnTo=${returnTo}`} replace />;
    }
    return <Navigate to={loginPathFor(location.pathname + location.search)} replace />;
  }
  if (roles && !roles.includes(user.role)) {
    // Another role's page, e.g. reached with Back after switching accounts: go to the user's own dashboard.
    return <Navigate to={homePath(user.role)} replace />;
  }
  return children;
}
