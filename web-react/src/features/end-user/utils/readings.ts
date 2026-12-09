// Turns daily meter readings into the rows and chart points of the Meter Data page.
import type { MeterReading } from "../../../shared/types/models";
import { formatShortDate } from "../../../shared/utils/format";
import { translate } from "../../../shared/i18n/i18n";
import { addDays, daysInRange, weekday } from "./dates";

export type Granularity = "day" | "week" | "month";

const MONTHS = ["Jan", "Feb", "Mar", "Apr", "May", "Jun", "Jul", "Aug", "Sep", "Oct", "Nov", "Dec"];

// One row of the table: a day, a 7-day block or a calendar month.
export interface ReadingBucket {
  key: string;
  label: string; // "24 Nov", "18 Nov – 24 Nov" or "Nov 2026"
  startDate: string;
  endDate: string;
  readingKwh: number; // meter register at the end of the bucket
  consumptionKwh: number; // the "difference": how much the register went up
  days: number; // days with data in this bucket
  notes: string;
}

// Groups readings (sorted by date) into buckets. Week buckets are 7-day blocks
// counted from `startDate`, so the current and previous periods line up.
export function groupReadings(
  readings: MeterReading[],
  granularity: Granularity,
  startDate: string,
): ReadingBucket[] {
  const buckets = new Map<string, ReadingBucket>();

  for (const r of readings) {
    let key: string;
    let label: string;
    let start: string;
    let end: string;
    if (granularity === "day") {
      key = start = end = r.date;
      label = formatShortDate(r.date);
    } else if (granularity === "week") {
      const index = Math.floor((daysInRange(startDate, r.date) - 1) / 7);
      start = addDays(startDate, index * 7);
      end = r.date;
      key = start;
      label = ""; // set below, once the bucket's last day is known
    } else {
      key = r.date.slice(0, 7); // "2026-11"
      start = `${key}-01`;
      end = r.date;
      label = `${MONTHS[Number(key.slice(5, 7)) - 1]} ${key.slice(0, 4)}`;
    }

    const bucket = buckets.get(key);
    if (bucket) {
      bucket.consumptionKwh += r.consumptionKwh;
      bucket.readingKwh = r.readingKwh; // readings are in date order, so the last one wins
      bucket.days += 1;
      bucket.endDate = r.date;
    } else {
      buckets.set(key, {
        key,
        label,
        startDate: start,
        endDate: end,
        readingKwh: r.readingKwh,
        consumptionKwh: r.consumptionKwh,
        days: 1,
        notes: "",
      });
    }
  }

  const list = [...buckets.values()];
  // A week ends on its last day with data, so the final week never runs past the range.
  if (granularity === "week")
    for (const b of list) b.label = `${formatShortDate(b.startDate)} – ${formatShortDate(b.endDate)}`;
  addNotes(list, granularity);
  return list;
}

// Explains each row compared with the rest of the period, using usage per day so
// a half-finished week or month is compared fairly.
function addNotes(buckets: ReadingBucket[], granularity: Granularity) {
  if (buckets.length < 2) return;
  const perDay = (b: ReadingBucket) => b.consumptionKwh / b.days;
  const totalKwh = buckets.reduce((sum, b) => sum + b.consumptionKwh, 0);
  const totalDays = buckets.reduce((sum, b) => sum + b.days, 0);
  const average = totalKwh / totalDays;
  const highest = Math.max(...buckets.map(perDay));
  const lowest = Math.min(...buckets.map(perDay));

  for (const b of buckets) {
    const notes: string[] = [];
    const change = ((perDay(b) - average) / average) * 100;
    if (perDay(b) === highest) notes.push(translate("Highest usage in this period"));
    else if (perDay(b) === lowest) notes.push(translate("Lowest usage in this period"));
    else if (change >= 20) notes.push(translate("Above average (+{change}%)", { change: change.toFixed(0) }));
    else if (change <= -20) notes.push(translate("Below average ({change}%)", { change: change.toFixed(0) }));
    if (granularity === "day" && [0, 6].includes(weekday(b.startDate))) notes.push(translate("Weekend"));
    if (granularity !== "day" && b.days < (granularity === "week" ? 7 : 28)) notes.push(translate("{days} days only", { days: b.days }));
    b.notes = notes.join(" · ");
  }
}

// A chart point: the current period's bucket next to the matching bucket of the
// previous period (null when the previous period has no data there).
export interface ComparisonPoint {
  label: string;
  current: number;
  previous: number | null;
}

export const compareBuckets = (current: ReadingBucket[], previous: ReadingBucket[]): ComparisonPoint[] =>
  current.map((b, i) => ({
    label: b.label,
    current: Number(b.consumptionKwh.toFixed(2)),
    previous: previous[i] ? Number(previous[i].consumptionKwh.toFixed(2)) : null,
  }));
