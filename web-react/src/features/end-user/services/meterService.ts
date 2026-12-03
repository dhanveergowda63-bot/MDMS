import { getAll, getJson } from "../../../services/api";
import {
  getMeterByNumber,
  getMeterDailyReadings,
  getMeterHourlyReadings,
  mapMeter,
  mapUser,
  meterLastDate,
} from "../../../services/mdms";
import type { MeterDto, UserDto } from "../../../services/mdms";
import type { MeterReading, User } from "../../../shared/types/models";
import type { HourlyReading } from "../types/endUser";

// The logged-in customer (name for the welcome banner).
export const getCustomer = async (userId: string, signal?: AbortSignal): Promise<User> =>
  mapUser(await getJson<UserDto>(`/users/${encodeURIComponent(userId)}`, undefined, signal));

// Meters the customer owns (meter number and zone name for the banner).
export const getCustomerMeters = async (customerId: string, signal?: AbortSignal) =>
  (await getAll<MeterDto>("/meters", { ownerId: customerId, sort: "meterNumber" }, signal)).map(mapMeter);

// Daily readings of one meter between two dates, both included (YYYY-MM-DD).
export const getDailyReadings = (meterId: string, from: string, to: string, signal?: AbortSignal) =>
  getMeterDailyReadings(meterId, from, to, signal);

// The newest daily reading of a meter, or null if it has none yet.
export const getLatestReading = async (
  meterId: string,
  signal?: AbortSignal,
): Promise<MeterReading | null> => {
  const meter = await getMeterByNumber(meterId, signal);
  const last = meterLastDate(meter);
  if (!last) return null;
  const rows = await getMeterDailyReadings(meterId, last, last, signal, meter.zoneId);
  return rows[0] ?? null;
};

// Hourly usage of one meter on one day (dashboard Day view).
export const getHourlyReadings = async (
  meterId: string,
  date: string,
  signal?: AbortSignal,
): Promise<HourlyReading[]> =>
  (await getMeterHourlyReadings(meterId, date, signal)).map((h) => ({
    id: `${meterId}-${date}-${h.hour}`,
    meterId,
    date,
    hour: `${String(h.hour).padStart(2, "0")}:00`,
    consumptionKwh: h.consumptionKwh,
  }));
