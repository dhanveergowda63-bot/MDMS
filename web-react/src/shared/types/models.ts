// Data models shared by more than one feature. Shapes match db.json
// (see scripts/generate-db.mjs).

export type UserRole = "enterprise" | "zone_admin" | "customer";
export type UserStatus = "Active" | "Deactivated";

export interface User {
  id: string;
  name: string;
  email: string;
  phone: string;
  role: UserRole;
  zoneId: string | null;
  status: UserStatus;
  joinedOn: string;
  deactivatedAt?: string | null; 
  meterCount?: number; // customers only
}

export interface Zone {
  id: string;
  name: string;
  location: string;
  pincode: string;
  description: string;
  adminId: string;
  adminName: string;
  status: "Active" | "Deactivated";
  totalMeters: number;
  totalUsers: number;
  latitude?: number;
  longitude?: number;
}

export type MeterStatus = "Active" | "Pending" | "Deactivated";
export type TariffCategory = "Domestic" | "Commercial" | "Industrial";

export interface Meter {
  apiId?: number;
  id: string;
  ownerId: string;
  ownerName: string;
  zoneId: string;
  zoneName: string;
  address: string;
  status: MeterStatus;
  lastReadingKwh: number | null;
  lastReadingAt: string | null;
  installedDate: string;
  tariffCategory: TariffCategory;
  latitude: number | null; // null for meters added before coordinates existed
  longitude: number | null;
}

export interface MeterReading {
  id: string;
  meterId: string;
  zoneId: string;
  date: string; // YYYY-MM-DD
  readingKwh: number; // cumulative register at the end of the day
  consumptionKwh: number;
}

export type AlertSeverity = "Critical" | "Warning" | "Info";
export type AlertStatus = "Open" | "Acknowledged" | "Resolved";

export interface Alert {
  id: string;
  meterId: string;
  zoneId: string;
  zoneName: string;
  type: string;
  severity: AlertSeverity;
  status: AlertStatus;
  message: string;
  observedValue: number | null; // what the rule measured; null on older alerts
  threshold: number | null;
  createdAt: string;
  resolvedAt?: string | null;
  statusChangedAt?: string;
  statusChangedBy?: number;
  statusChangeNote?: string;
}
