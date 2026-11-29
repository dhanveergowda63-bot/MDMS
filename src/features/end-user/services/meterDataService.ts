import { eq, fetchPage } from "../../../services/query";
import type { Meter, MeterReading } from "../../../shared/types/models";
import { addDays, daysInRange } from "../utils/dates";
import { getCustomerMeters, getDailyReadings } from "./meterService";

export interface MeterDataContext {
  meter: Meter;
  firstDate: string | null; // oldest reading, "YYYY-MM-DD"
  lastDate: string | null; // newest reading
}

const edgeReading = async (meterId: string, direction: "asc" | "desc", signal?: AbortSignal) => {
  const page = await fetchPage<MeterReading>(
    "/meterReadings",
    { perPage: 1, sort: { field: "date", direction }, where: { meterId: eq(meterId) } },
    signal,
  );
  return page.data[0]?.date ?? null;
};

// The customer's meter and the dates its readings cover (limits for the date pickers).
export async function getMeterDataContext(
  customerId: string,
  signal?: AbortSignal,
): Promise<MeterDataContext> {
  const meters = await getCustomerMeters(customerId, signal);
  const meter = meters.find((m) => m.status === "Active") ?? meters[0];
  if (!meter) throw new Error("This customer has no meter yet.");
  const [firstDate, lastDate] = await Promise.all([
    edgeReading(meter.id, "asc", signal),
    edgeReading(meter.id, "desc", signal),
  ]);
  return { meter, firstDate, lastDate };
}

export interface PeriodReadings {
  current: MeterReading[];
  previous: MeterReading[]; // the same number of days just before `from`
  previousFrom: string;
  previousTo: string;
}

// Readings for the chosen range and for the period of equal length before it,
// fetched in one request and split here.
export async function getPeriodReadings(
  meterId: string,
  from: string,
  to: string,
  signal?: AbortSignal,
): Promise<PeriodReadings> {
  const length = daysInRange(from, to);
  const previousFrom = addDays(from, -length);
  const previousTo = addDays(from, -1);
  const readings = await getDailyReadings(meterId, previousFrom, to, signal);
  return {
    current: readings.filter((r) => r.date >= from),
    previous: readings.filter((r) => r.date < from),
    previousFrom,
    previousTo,
  };
}
