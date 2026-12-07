import { sessionStore } from "./session";

// Last user activity (pointer, keys, scroll) for the Enterprise "Auto-logout after inactivity".
// Kept next to the session (sessionStorage or localStorage), so tabs sharing a remembered
// session share it too: one idle tab must not sign out a tab that is in use.
// API calls do not count: the notification bell polls the API on its own.
const KEY = "mdms.lastActivity";
const STORE_EVERY_MS = 5_000;

let lastHere = 0; // this tab
let lastStored = 0; // when this tab last wrote KEY

function stored(): number {
  try {
    return Number(sessionStore()?.getItem(KEY)) || 0;
  } catch {
    return 0;
  }
}

/** When the user last did something, in ms; 0 when unknown. */
export const lastActivity = (): number => Math.max(lastHere, stored());

/** Records activity now. Writes to storage at most every few seconds unless `force`. */
export function markActivity(force = false): void {
  const now = Date.now();
  lastHere = now;
  if (!force && now - lastStored < STORE_EVERY_MS) return;
  lastStored = now;
  try {
    sessionStore()?.setItem(KEY, String(now));
  } catch {
    // Storage blocked: only this tab knows.
  }
}

/** True when the user has done nothing for `limitMs`. Unknown counts as active. */
export function isIdle(limitMs: number): boolean {
  const last = lastActivity();
  return last > 0 && Date.now() - last >= limitMs;
}
