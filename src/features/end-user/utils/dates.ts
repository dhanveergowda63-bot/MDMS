// Small helpers for "YYYY-MM-DD" date strings. They work in UTC so a date
// never shifts by a day because of the browser's time zone.

const toDate = (date: string) => new Date(`${date}T00:00:00Z`);
const toText = (d: Date) => d.toISOString().slice(0, 10);

// addDays("2026-11-24", -6) -> "2026-11-18"
export function addDays(date: string, days: number): string {
  const d = toDate(date);
  d.setUTCDate(d.getUTCDate() + days);
  return toText(d);
}

// monthStart("2026-11-24") -> "2026-11-01"
export const monthStart = (date: string): string => `${date.slice(0, 7)}-01`;

// Week of the month: days 1-7 are week 1, 8-14 week 2, ... 29-31 week 5.
export const weekOfMonth = (date: string): number =>
  Math.ceil(Number(date.slice(8, 10)) / 7);

// Number of days from `from` to `to`, both included: ("2026-11-01", "2026-11-07") -> 7.
export const daysInRange = (from: string, to: string): number =>
  Math.round((toDate(to).getTime() - toDate(from).getTime()) / 86_400_000) + 1;

// 0 = Sunday ... 6 = Saturday.
export const weekday = (date: string): number => toDate(date).getUTCDay();

// Today in the browser, as "YYYY-MM-DD".
export const today = (): string => toText(new Date());
