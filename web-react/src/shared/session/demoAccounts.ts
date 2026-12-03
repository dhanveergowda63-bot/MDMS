import type { AppRole } from "../layout/menuConfig";

// TEMPORARY (Phase 1): there is no real login yet, so role areas use demo
// accounts from the seeded database (ids match backend/Mdms.Data seed). Replace these with the logged-in user in Phase 2.
export interface DemoAccount {
  userId: string;
  name: string;
  email: string;
  zoneId: string | null;
}

export const demoAccounts: Record<AppRole, DemoAccount> = {
  // User 10 has one meter and 12 months of bills with daily rows.
  user: { userId: "10", name: "Aatmaja Ahuja", email: "aatmaja.ahuja10@example.com", zoneId: "1" },
  zone: { userId: "2", name: "Chatur Acharya", email: "chatur.acharya2@example.com", zoneId: "1" },
  enterprise: { userId: "1", name: "Divya Kapoor", email: "divya.kapoor1@example.com", zoneId: null },
};

const ZONE_DEMO_ACCOUNT_KEY = "mdms.demoZoneAccount";

function isDemoAccount(value: unknown): value is DemoAccount {
  if (typeof value !== "object" || value === null) return false;
  const account = value as Record<string, unknown>;
  return (
    typeof account.userId === "string" &&
    typeof account.name === "string" &&
    typeof account.email === "string" &&
    (typeof account.zoneId === "string" || account.zoneId === null)
  );
}

export function getZoneDemoAccount(): DemoAccount {
  const stored = localStorage.getItem(ZONE_DEMO_ACCOUNT_KEY);
  if (!stored) return demoAccounts.zone;

  const account: unknown = JSON.parse(stored);
  if (!isDemoAccount(account)) {
    throw new Error("Stored demo zone account is invalid. Select a zone admin account again from Login.");
  }
  return account;
}

export function setZoneDemoAccount(account: DemoAccount): void {
  localStorage.setItem(ZONE_DEMO_ACCOUNT_KEY, JSON.stringify(account));
}
