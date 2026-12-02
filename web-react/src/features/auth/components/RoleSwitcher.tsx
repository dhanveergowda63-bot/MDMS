import { useState } from "react";
import { useApi } from "../../../shared/hooks/useApi";
import { useAuth } from "../../../shared/auth/auth-context";
import { errorMessage } from "../../../shared/utils/format";
import { demoAccounts } from "../../../shared/session/demoAccounts";
import { getZoneDemoAccounts } from "../services/demoAccountService";
import "./auth.css";

const quickAccounts = [
  { label: "End-user", email: demoAccounts.user.email },
  { label: "Zone admin", email: demoAccounts.zone.email },
  { label: "Enterprise", email: demoAccounts.enterprise.email },
];

// TEMPORARY: dev-only quick sign-in through the mock login. Shown only while
// authMode is "mock"; remove together with the mock when the API login is ready.
export default function RoleSwitcher() {
  const zoneAccounts = useApi(getZoneDemoAccounts, "demo-zone-accounts");
  const { login } = useAuth();
  const [error, setError] = useState<string | null>(null);

  // LoginPage redirects as soon as the user is signed in.
  const signIn = (email: string) => {
    setError(null);
    login(email, "dev-mock", false).catch(() => setError(`Could not sign in as ${email}.`));
  };

  return (
    <div className="role-switcher">
      <p className="role-switcher__title">Dev quick sign-in (no backend yet)</p>
      <div className="role-switcher__links">
        {quickAccounts.map((account) => (
          <button
            key={account.label}
            type="button"
            className="auth-link role-switcher__button"
            onClick={() => signIn(account.email)}
          >
            {account.label}
          </button>
        ))}
      </div>
      <p className="role-switcher__title">Choose a zone admin account</p>
      {zoneAccounts.loading && <p className="role-switcher__status">Loading zone accounts…</p>}
      {Boolean(zoneAccounts.error) && (
        <p className="role-switcher__error" role="alert">
          Could not load zone accounts: {errorMessage(zoneAccounts.error)}
        </p>
      )}
      {error && (
        <p className="role-switcher__error" role="alert">
          {error}
        </p>
      )}
      {zoneAccounts.data && (
        <div className="role-switcher__zone-links">
          {zoneAccounts.data.map((account) => (
            <button
              key={account.zoneId}
              type="button"
              className="role-switcher__zone-link role-switcher__button"
              onClick={() => signIn(account.email)}
            >
              {account.zoneName} — {account.name}
            </button>
          ))}
        </div>
      )}
    </div>
  );
}
