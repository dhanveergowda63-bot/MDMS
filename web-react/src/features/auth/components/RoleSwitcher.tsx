import { Link } from "react-router-dom";
import { useApi } from "../../../shared/hooks/useApi";
import { errorMessage } from "../../../shared/utils/format";
import { demoAccounts, setZoneDemoAccount } from "../../../shared/session/demoAccounts";
import { getZoneDemoAccounts } from "../services/demoAccountService";
import "./auth.css";

const roles = [
  { label: "End-user", to: "/user/dashboard" },
  { label: "Zone admin", to: "/zone/dashboard" },
  { label: "Enterprise", to: "/enterprise/dashboard" },
];

// TEMPORARY: remove when real login and role checks are added
export default function RoleSwitcher() {
  const zoneAccounts = useApi(getZoneDemoAccounts, "demo-zone-accounts");

  return (
    <div className="role-switcher">
      <p className="role-switcher__title">
        Temporary role links (Phase 1 only)
      </p>
      <div className="role-switcher__links">
        {roles.map((role) => (
          <Link
            key={role.to}
            to={role.to}
            className="auth-link"
            onClick={() => {
              if (role.to === "/zone/dashboard") setZoneDemoAccount(demoAccounts.zone);
            }}
          >
            {role.label}
          </Link>
        ))}
      </div>
      <p className="role-switcher__title">Choose a zone admin account</p>
      {zoneAccounts.loading && <p className="role-switcher__status">Loading zone accounts…</p>}
      {Boolean(zoneAccounts.error) && (
        <p className="role-switcher__error" role="alert">
          Could not load zone accounts: {errorMessage(zoneAccounts.error)}
        </p>
      )}
      {zoneAccounts.data && (
        <div className="role-switcher__zone-links">
          {zoneAccounts.data.map((account) => (
            <Link
              key={account.zoneId}
              to="/zone/dashboard"
              className="role-switcher__zone-link"
              onClick={() => setZoneDemoAccount(account)}
            >
              {account.zoneName} — {account.name}
            </Link>
          ))}
        </div>
      )}
    </div>
  );
}
