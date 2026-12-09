import { getAll, getInChunks, getJson, istDate, shiftDate } from "./api";
import type { PagedResult } from "./api";
import type {
  Alert,
  AlertSeverity,
  AlertStatus,
  Meter,
  MeterReading,
  MeterStatus,
  TariffCategory,
  User,
  UserRole,
  UserStatus,
  Zone,
} from "../shared/types/models";

// DTOs of the C# API (backend/Mdms.Contracts) and their mapping to the React models.
// Ids are numbers in the API and strings in React. Meters are the exception: React uses
// the meter number ("M-1001") as the id, so the numeric id is looked up when needed.

export interface ZoneDto {
  id: number;
  name: string;
  location: string;
  pincode: string;
  latitude: number;
  longitude: number;
  description: string | null;
  adminId: number | null;
  adminName: string | null;
  status: string;
  totalMeters: number;
  totalUsers: number;
}

export interface UserDto {
  id: number;
  name: string;
  email: string;
  phone: string | null;
  role: string;
  zoneId: number | null;
  zoneName: string | null;
  status: string;
  createdAt: string;
  meterCount: number;
}

export interface MeterDto {
  id: number;
  meterNumber: string;
  ownerId: number;
  ownerName: string;
  zoneId: number;
  zoneName: string;
  address: string;
  status: string;
  tariffCategory: string;
  installedOn: string;
  latitude: number | null;
  longitude: number | null;
  lastReadingKwh: number | null;
  lastReadingAt: string | null;
}

export interface AlertDto {
  id: number;
  meterId: number;
  meterNumber: string;
  type: string;
  severity: string;
  status: string;
  message: string;
  observedValue: number | null;
  threshold: number | null;
  createdAt: string;
  resolvedAt: string | null;
  statusChangedAt?: string;
  statusChangedBy?: number;
  statusChangeNote?: string;
  zoneId: number;
  zoneName: string;
}

export interface DailyReadingDto {
  date: string;
  readingKwh: number;
  consumptionKwh: number;
}

export interface HourlyReadingDto {
  hour: number;
  readingKwh: number;
  consumptionKwh: number;
}

export interface ZoneDailyConsumptionDto {
  date: string;
  totalKwh: number;
  meterCount: number;
  avgKwhPerMeter: number;
}

const str = (id: number | null | undefined) => (id === null || id === undefined ? "" : String(id));

export const mapZone = (z: ZoneDto): Zone => ({
  id: str(z.id),
  name: z.name,
  location: z.location,
  pincode: z.pincode,
  description: z.description ?? "",
  adminId: str(z.adminId),
  adminName: z.adminName ?? "",
  status: z.status as Zone["status"],
  totalMeters: z.totalMeters,
  totalUsers: z.totalUsers,
  latitude: z.latitude,
  longitude: z.longitude,
});

export const mapUser = (u: UserDto): User => ({
  id: str(u.id),
  name: u.name,
  email: u.email,
  phone: u.phone ?? "",
  role: u.role as UserRole,
  zoneId: u.zoneId === null ? null : str(u.zoneId),
  status: u.status as UserStatus,
  joinedOn: istDate(u.createdAt),
  meterCount: u.meterCount,
});

// meter number -> numeric id, filled by every meter or alert the API returns
const meterIds = new Map<string, number>();

export function mapMeter(m: MeterDto): Meter {
  meterIds.set(m.meterNumber, m.id);
  return {
    id: m.meterNumber,
    apiId: m.id,
    ownerId: str(m.ownerId),
    ownerName: m.ownerName,
    zoneId: str(m.zoneId),
    zoneName: m.zoneName,
    address: m.address,
    status: m.status as MeterStatus,
    lastReadingKwh: m.lastReadingKwh,
    lastReadingAt: m.lastReadingAt,
    installedDate: m.installedOn,
    tariffCategory: m.tariffCategory as TariffCategory,
    latitude: m.latitude,
    longitude: m.longitude,
  };
}

export function mapAlert(a: AlertDto): Alert {
  meterIds.set(a.meterNumber, a.meterId);
  return {
    id: str(a.id),
    meterId: a.meterNumber,
    zoneId: str(a.zoneId),
    zoneName: a.zoneName,
    type: a.type,
    severity: a.severity as AlertSeverity,
    status: a.status as AlertStatus,
    message: a.message,
    observedValue: a.observedValue ?? null,
    threshold: a.threshold ?? null,
    createdAt: a.createdAt,
    resolvedAt: a.resolvedAt,
    statusChangedAt: a.statusChangedAt,
    statusChangedBy: a.statusChangedBy,
    statusChangeNote: a.statusChangeNote,
  };
}

export const mapReading = (meterNumber: string, zoneId: string) => (r: DailyReadingDto): MeterReading => ({
  id: `${meterNumber}-${r.date}`,
  meterId: meterNumber,
  zoneId,
  date: r.date,
  readingKwh: r.readingKwh,
  consumptionKwh: r.consumptionKwh,
});

// ---- shared requests ----

const notFound = (what: string) => Object.assign(new Error(`${what} not found.`), { status: 404 });

// A meter by its number (the id React uses in routes).
export async function getMeterByNumber(meterNumber: string, signal?: AbortSignal): Promise<Meter> {
  const known = meterIds.get(meterNumber);
  if (known !== undefined) return mapMeter(await getJson<MeterDto>(`/meters/${known}`, undefined, signal));

  const res = await getJson<PagedResult<MeterDto>>("/meters", { search: meterNumber, pageSize: 20 }, signal);
  const dto = res.items.find((m) => m.meterNumber === meterNumber);
  if (!dto) throw notFound(`Meter ${meterNumber}`);
  return mapMeter(dto);
}

export async function resolveMeterId(meterNumber: string, signal?: AbortSignal): Promise<number> {
  const known = meterIds.get(meterNumber);
  if (known !== undefined) return known;
  await getMeterByNumber(meterNumber, signal);
  return meterIds.get(meterNumber)!;
}

// Daily readings of one meter, both dates included, oldest first.
export async function getMeterDailyReadings(
  meterNumber: string,
  from: string,
  to: string,
  signal?: AbortSignal,
  zoneId = "",
  through?: string,
): Promise<MeterReading[]> {
  if (from > to) return [];
  const id = await resolveMeterId(meterNumber, signal);
  const rows = await getInChunks(from, to, (f, t) =>
    getJson<DailyReadingDto[]>(`/meters/${id}/readings`, { from: f, to: t, through }, signal),
  );
  return rows.map(mapReading(meterNumber, zoneId));
}

export async function getMeterHourlyReadings(
  meterNumber: string, date: string, signal?: AbortSignal, options?: { through: string; aggregate: boolean },
) {
  const id = await resolveMeterId(meterNumber, signal);
  return getJson<HourlyReadingDto[]>(`/meters/${id}/readings/hourly`, { date, ...options }, signal);
}

// Newest day with a reading of this meter (India time), or null.
export const meterLastDate = (meter: Meter) => (meter.lastReadingAt ? istDate(meter.lastReadingAt) : null);

// Newest day with readings in the whole system. Asked once per page load.
// The shared request gets no AbortSignal: one caller cancelling it (e.g. React StrictMode's
// first mount) would fail every other caller waiting on the same promise.
let latestDate: Promise<string> | null = null;

export async function findLatestReadingDay(signal?: AbortSignal): Promise<string | null> {
  const meters = await getJson<PagedResult<MeterDto>>("/meters", { sort: "-lastReadingAt", pageSize: 1 }, signal);
  const last = meters.items[0]?.lastReadingAt;
  return last ? istDate(last) : null;
}

export function getLatestDataDate(): Promise<string> {
  latestDate ??= findLatestReadingDay()
    .then((date) => date ?? new Date().toISOString().slice(0, 10))
    .catch((error: unknown) => {
      latestDate = null;
      throw error;
    });
  return latestDate;
}

export async function getZoneDaily(
  zoneId: string,
  from: string,
  to: string,
  signal?: AbortSignal,
): Promise<ZoneDailyConsumptionDto[]> {
  if (from > to) return [];
  return getInChunks(from, to, (f, t) =>
    getJson<ZoneDailyConsumptionDto[]>(`/zones/${zoneId}/consumption`, { from: f, to: t }, signal),
  );
}

// The last `days` days of data of every zone, as rows tagged with the zone id.
export async function getAllZonesDaily(days: number, signal?: AbortSignal) {
  const to = await getLatestDataDate();
  const from = shiftDate(to, -(days - 1));
  const zones = (await getAll<ZoneDto>("/zones", { sort: "name" }, signal)).map(mapZone);
  const perZone = await Promise.all(zones.map((z) => getZoneDaily(z.id, from, to, signal)));
  return {
    from,
    to,
    zones,
    rows: perZone.flatMap((rows, i) => rows.map((r) => ({ ...r, zoneId: zones[i].id }))),
  };
}
