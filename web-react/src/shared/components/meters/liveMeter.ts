import { getJson, istDate, shiftDate } from "../../../services/api";
import { getMeterDailyReadings, getMeterHourlyReadings, resolveMeterId } from "../../../services/mdms";
import { translate } from "../../i18n/i18n";
import type { Meter, MeterReading } from "../../types/models";
import { formatMonth, formatShortDate } from "../../utils/format";
import type { TimeRange } from "../charts/TimeRangeToggle";

const START = "0001-01-01T00:00:00Z";
const PAGE_SIZE = 100;
const PAGES_PER_POLL = 3;
const DAY_MS = 86_400_000;

export interface DateRange {
  from: string;
  to: string;
}

interface LatestReading {
  readAt: string;
  registerKwh: number;
  consumptionKwh: number;
}

interface LatestPage {
  meterId: number;
  readings: LatestReading[];
  nextCursor: string | null;
  hasMore: boolean;
  serverTime: string;
}

export interface LiveMeterSnapshot {
  latest?: LatestReading;
  cursor: string;
  syncedAt: string;
  anchor: string;
  daily: Map<string, MeterReading>;
  hourly: Map<number, number>;
}

export interface LiveMeterSelection {
  range: TimeRange;
  date?: string;
  // A null analysis range follows the latest 30 days. Undefined disables analysis.
  analysis?: DateRange | null;
}

const monthStart = (date: string, offset = 0) => {
  const shifted = new Date(date.slice(0, 7) + "-01T00:00:00Z");
  shifted.setUTCMonth(shifted.getUTCMonth() + offset);
  return shifted.toISOString().slice(0, 10);
};

function periodStart(range: TimeRange, date: string) {
  switch (range) {
    case "day": return date;
    case "week": return shiftDate(date, -6);
    case "month": return monthStart(date);
    case "year": return monthStart(date, -11);
  }
}

export function analysisDates(selection: DateRange | null, latestDate: string) {
  const current = selection ?? { from: shiftDate(latestDate, -29), to: latestDate };
  const days = (Date.parse(current.to) - Date.parse(current.from)) / DAY_MS + 1;
  return { ...current, previousFrom: shiftDate(current.from, -days), previousTo: shiftDate(current.from, -1) };
}

// Keep only the chart and analysis windows. A pinned chart and a rolling
// archive may be years apart, so neither request nor cache the gap.
function dailyWindows(selection: LiveMeterSelection, anchor: string, latestDate: string): DateRange[] {
  const chart = selection.range === "day" ? undefined : { from: periodStart(selection.range, anchor), to: anchor };
  if (selection.analysis === undefined) return chart ? [chart] : [];
  const analysis = analysisDates(selection.analysis, latestDate);
  const history = { from: analysis.previousFrom, to: analysis.to };
  if (!chart) return [history];
  const [first, second] = chart.from < history.from ? [chart, history] : [history, chart];
  if (second.from > shiftDate(first.to, 1)) return [first, second];
  return [{ from: first.from, to: first.to > second.to ? first.to : second.to }];
}

// Preserve the API's microsecond cursor precision, including offsets.
function readingStamp(value: string) {
  const [, seconds, fraction = "", offset] = /^(.*:\d{2})(?:\.(\d{1,6}))?(Z|[+-]\d{2}:\d{2})$/.exec(value) ?? [];
  return BigInt(Date.parse(seconds + offset)) * 1000n + BigInt(fraction.padEnd(6, "0"));
}

const addKwh = (a: number, b: number) => Math.round(a * 1000 + b * 1000) / 1000;

export function applyMeterPage(
  snapshot: LiveMeterSnapshot,
  page: LatestPage,
  meter: Pick<Meter, "id" | "zoneId">,
  selection: LiveMeterSelection,
): LiveMeterSnapshot {
  let cursor = snapshot.cursor;
  let frontier = readingStamp(cursor);
  const readings = page.readings.filter((reading) => {
    const stamp = readingStamp(reading.readAt);
    if (stamp <= frontier) return false;
    frontier = stamp;
    cursor = reading.readAt;
    return true;
  });
  const latest = readings.at(-1);
  if (!latest) return { ...snapshot, syncedAt: page.serverTime };

  const latestDay = istDate(latest.readAt);
  const anchor = selection.date ?? latestDay;
  const windows = dailyWindows(selection, anchor, latestDay);
  const withinWindow = (day: string) => windows.some(({ from, to }) => day >= from && day <= to);
  let daily = snapshot.daily;
  let hourly = anchor === snapshot.anchor ? snapshot.hourly : new Map<number, number>();
  for (const day of daily.keys()) {
    if (!withinWindow(day)) {
      if (daily === snapshot.daily) daily = new Map(daily);
      daily.delete(day);
    }
  }
  for (const reading of readings) {
    const day = istDate(reading.readAt);
    if (selection.range === "day" && day === anchor) {
      const hour = new Date(Date.parse(reading.readAt) + 330 * 60_000).getUTCHours();
      if (hourly === snapshot.hourly) hourly = new Map(hourly);
      hourly.set(hour, addKwh(hourly.get(hour) ?? 0, reading.consumptionKwh));
    }
    if (withinWindow(day)) {
      if (daily === snapshot.daily) daily = new Map(daily);
      const old = daily.get(day);
      daily.set(day, {
        id: `${meter.id}-${day}`,
        meterId: meter.id,
        zoneId: meter.zoneId,
        date: day,
        readingKwh: reading.registerKwh,
        consumptionKwh: addKwh(old?.consumptionKwh ?? 0, reading.consumptionKwh),
      });
    }
  }
  return { anchor, daily, hourly, latest, cursor, syncedAt: page.serverTime };
}

export async function refreshLiveMeter(
  meter: Meter,
  selection: LiveMeterSelection,
  signal: AbortSignal,
  previous?: LiveMeterSnapshot,
): Promise<LiveMeterSnapshot> {
  const id = meter.apiId ?? await resolveMeterId(meter.id, signal);
  const path = `/meters/${id}/readings/latest`;
  async function loadPage(limit: number, cursor?: string) {
    const page = await getJson<LatestPage>(path, { limit, ...(cursor ? { cursor } : {}) }, signal);
    signal.throwIfAborted();
    if (page.meterId !== id || !Array.isArray(page.readings) || typeof page.hasMore !== "boolean"
      || !Number.isFinite(Date.parse(page.serverTime)) || page.readings.some((reading) =>
        !Number.isFinite(reading.registerKwh) || !Number.isFinite(reading.consumptionKwh)))
      throw new Error("Invalid incremental readings response.");
    return page;
  }
  if (!previous) {
    const seed = await loadPage(1);
    const latest = seed.readings.at(-1);
    const latestDate = istDate(latest?.readAt ?? seed.serverTime);
    const anchor = selection.date ?? latestDate;
    if (latest && (!seed.nextCursor || readingStamp(seed.nextCursor) !== readingStamp(latest.readAt)))
      throw new Error("Invalid incremental readings response.");
    const cursor = seed.nextCursor ?? START;
    const daily = new Map<string, MeterReading>();
    if (latest) {
      for (const { from, to } of dailyWindows(selection, anchor, latestDate)) {
        const rows = await getMeterDailyReadings(meter.id, from, to, signal, meter.zoneId, cursor);
        for (const row of rows) daily.set(row.date, row);
      }
    }
    const hourly = latest && selection.range === "day"
      ? await getMeterHourlyReadings(meter.id, anchor, signal, { through: cursor, aggregate: true }) : [];
    return {
      latest, cursor, anchor, syncedAt: seed.serverTime, daily,
      hourly: new Map(hourly.map((row) => [row.hour, row.consumptionKwh])),
    };
  }

  let snapshot = previous;
  for (let index = 0; index < PAGES_PER_POLL; index++) {
    signal.throwIfAborted();
    const page = await loadPage(PAGE_SIZE, snapshot.cursor);
    const next = applyMeterPage(snapshot, page, meter, selection);
    const advanced = next.cursor !== snapshot.cursor;
    if ((page.nextCursor && readingStamp(page.nextCursor) !== readingStamp(next.cursor))
      || (!page.nextCursor && advanced) || (page.hasMore && !advanced)) {
      throw new Error("The reading cursor did not advance.");
    }
    snapshot = { ...next, cursor: page.nextCursor ?? next.cursor };
    if (!page.hasMore) break;
  }
  return snapshot;
}

export function meterChart(snapshot: LiveMeterSnapshot, range: TimeRange) {
  const { anchor } = snapshot;
  if (range === "day") {
    return {
      hasReadings: snapshot.hourly.size > 0,
      points: Array.from({ length: 24 }, (_, hour) => ({
        label: `${String(hour).padStart(2, "0")}:00`, kwh: snapshot.hourly.get(hour) ?? 0,
      })),
    };
  }
  const from = periodStart(range, anchor);
  const length = range === "week" ? 7 : range === "year" ? 12
    : Math.ceil(Number(shiftDate(monthStart(anchor, 1), -1).slice(-2)) / 7);
  const points = Array.from({ length }, (_, i) => ({
    label: range === "week" ? formatShortDate(shiftDate(from, i))
      : range === "year" ? formatMonth(monthStart(from, i))
      : translate("Week {n}", { n: i + 1 }),
    kwh: 0,
  }));
  const months = new Map(Array.from({ length: 12 }, (_, i) => [monthStart(from, i).slice(0, 7), i]));
  let hasReadings = false;
  for (const [day, row] of snapshot.daily) {
    if (day < from || day > anchor) continue;
    const index = range === "week" ? (Date.parse(day) - Date.parse(from)) / DAY_MS
      : range === "month" ? Math.floor((Number(day.slice(-2)) - 1) / 7)
      : months.get(day.slice(0, 7))!;
    points[index].kwh = addKwh(points[index].kwh, row.consumptionKwh);
    hasReadings = true;
  }
  return { points, hasReadings };
}
