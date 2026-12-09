import { shiftDate } from "../../../services/api";
import { getMeterDailyReadings, meterLastDate } from "../../../services/mdms";
import type { Meter } from "../../../shared/types/models";

export interface MeterDataContext {
  firstDate: string | null; // oldest reading, "YYYY-MM-DD"
  lastDate: string | null; // newest reading
}

// The API has no "first reading" query: read back up to two years from the newest
// reading (never before installation) and take the oldest day that came back.
const firstReadingDate = async (meter: Meter, last: string, signal?: AbortSignal) => {
  const twoYearsBack = shiftDate(last, -730);
  const from = meter.installedDate > twoYearsBack ? meter.installedDate : twoYearsBack;
  const rows = await getMeterDailyReadings(meter.id, from, last, signal, meter.zoneId);
  return rows[0]?.date ?? null;
};

export function selectCustomerMeter(meters: readonly Meter[], meterNumber: string | null) {
  return meters.find((meter) => meter.id === meterNumber)
    ?? meters.find((meter) => meter.status === "Active")
    ?? meters[0];
}

// The available date bounds for a meter already selected from the customer's meters.
export async function getMeterDataContext(
  meter: Meter,
  signal?: AbortSignal,
): Promise<MeterDataContext> {
  const lastDate = meterLastDate(meter);
  const firstDate = lastDate ? await firstReadingDate(meter, lastDate, signal) : null;
  return { firstDate, lastDate };
}
