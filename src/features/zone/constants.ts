import { getZoneDemoAccount } from "../../shared/session/demoAccounts";

// TEMPORARY (Phase 1): selected from the demo zone-admin accounts.
export const getCurrentZoneId = () => getZoneDemoAccount().zoneId ?? "ZN-001";

// Phase 1 is read-only: forms validate but nothing is saved yet.
export const NOT_SAVED_NOTE = "Saving to the server comes in Phase 2.";
