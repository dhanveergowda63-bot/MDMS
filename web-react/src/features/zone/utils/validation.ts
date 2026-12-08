import { istDate } from "../../../services/api";
import type { FormErrors } from "../../../shared/hooks/useForm";
import { parseCoordinate } from "../../../shared/maps/geography";
import { translate } from "../../../shared/i18n/i18n";
import type { CustomerFormValues, MeterFormValues, SettingsFormValues } from "../types/zone";

const EMAIL_RE = /^[^\s@]+@[^\s@]+\.[^\s@]{2,}$/;
// Indian mobile: optional +91, then 10 digits starting with 6-9
const PHONE_RE = /^(\+91[\s-]?)?[6-9]\d{9}$/;
const METER_ID_RE = /^M-\d{4,}$/;
const NAME_RE = /^[A-Za-z][A-Za-z .'-]*$/;
const METER_TARIFFS = ["Domestic", "Commercial", "Industrial"];

export const normalizeMeterNumber = (value: string) => value.trim().toUpperCase();
export const normalizeCustomerPhone = (value: string) => value.trim().replace(/\s+/g, " ");

function coordinateError(value: string, label: string, limit: number): string | undefined {
  const n = parseCoordinate(value);
  if (!Number.isFinite(n)) return translate("{label} must be a number.", { label: translate(label) });
  if (Math.abs(n) > limit)
    return translate("{label} must be between -{limit} and {limit}.", { label: translate(label), limit });
  return undefined;
}

export function validateMeterForm(
  v: MeterFormValues,
  { requireCoordinates = false, requireOwner = true, editing = false } = {},
): FormErrors<MeterFormValues> {
  const errors: FormErrors<MeterFormValues> = {};
  if (!editing) {
    const id = normalizeMeterNumber(v.meterId);
    if (!id) errors.meterId = "Meter number is required.";
    else if (!METER_ID_RE.test(id)) errors.meterId = "Use M- followed by at least four digits, for example M-1234.";
    else if (id.length > 20) errors.meterId = "Meter number must be 20 characters or fewer.";
  }

  if (requireOwner && !v.ownerId) errors.ownerId = "Choose the customer who owns this meter.";

  const address = v.address.trim();
  if (!address) errors.address = "Installation address is required.";
  else if (address.length < 5) errors.address = "Address is too short.";
  else if (address.length > 120) errors.address = "Keep the address under 120 characters.";

  if (!v.tariffCategory) errors.tariffCategory = "Choose a tariff category.";
  else if (!METER_TARIFFS.includes(v.tariffCategory)) errors.tariffCategory = "Choose Domestic, Commercial or Industrial.";

  const installedDate = v.installedDate;
  const installedAt = new Date(`${installedDate}T00:00:00Z`);
  if (!installedDate) errors.installedDate = "Installation date is required.";
  else if (!/^\d{4}-\d{2}-\d{2}$/.test(installedDate) || !Number.isFinite(installedAt.getTime()) ||
    installedAt.toISOString().slice(0, 10) !== installedDate || installedDate.startsWith("0000-")) {
    errors.installedDate = "Enter a valid installation date.";
  } else if (installedDate > istDate(new Date().toISOString())) errors.installedDate = "Installation date cannot be in the future.";

  const lat = v.latitude.trim();
  const lng = v.longitude.trim();
  const latitudeError = lat ? coordinateError(lat, "Latitude", 90) : undefined;
  const longitudeError = lng ? coordinateError(lng, "Longitude", 180) : undefined;
  if (latitudeError) errors.latitude = latitudeError;
  else if (!lat && (requireCoordinates || lng)) errors.latitude = "Enter a latitude or choose a point on the map.";
  if (longitudeError) errors.longitude = longitudeError;
  else if (!lng && (requireCoordinates || lat)) errors.longitude = "Enter a longitude or choose a point on the map.";

  return errors;
}

export function validateCustomerForm(v: CustomerFormValues): FormErrors<CustomerFormValues> {
  const errors: FormErrors<CustomerFormValues> = {};
  const name = v.name.trim();
  if (!name) errors.name = "Full name is required.";
  else if (name.length < 2 || name.length > 60) errors.name = "Name must be 2 to 60 characters.";
  else if (!NAME_RE.test(name)) errors.name = "Use letters, spaces, dots, apostrophes or hyphens only.";

  const email = v.email.trim();
  if (!email) errors.email = "Email is required.";
  else if (!EMAIL_RE.test(email)) errors.email = "Enter a valid email address.";
  else if (email.length > 254) errors.email = "Email must be 254 characters or fewer.";

  const phone = normalizeCustomerPhone(v.phone);
  if (!phone) errors.phone = "Phone number is required.";
  else if (!PHONE_RE.test(phone)) errors.phone = "Enter a 10-digit mobile number, e.g. +91 9876543210.";

  return errors;
}

export interface DateRangeErrors {
  from?: string;
  to?: string;
}

// Dates are YYYY-MM-DD strings, so string comparison is date comparison.
export function validateDateRange(from: string, to: string, min: string, max: string): DateRangeErrors {
  const errors: DateRangeErrors = {};
  if (!from) errors.from = "Choose a start date.";
  else if (from < min || from > max) errors.from = translate("Data is available from {min} to {max}.", { min, max });
  if (!to) errors.to = "Choose an end date.";
  else if (to < min || to > max) errors.to = translate("Data is available from {min} to {max}.", { min, max });
  if (!errors.from && !errors.to && from > to) errors.to = "End date must be on or after the start date.";
  return errors;
}

// Parses a numeric input; returns null when it is not a finite number.
const toNumber = (s: string): number | null => (s.trim() === "" || !Number.isFinite(Number(s)) ? null : Number(s));

export function validateSettingsForm(v: SettingsFormValues): FormErrors<SettingsFormValues> {
  const errors: FormErrors<SettingsFormValues> = {};

  const high = toNumber(v.highConsumptionKwh);
  if (high === null) errors.highConsumptionKwh = "Enter a number.";
  else if (high <= 0 || high > 1000) errors.highConsumptionKwh = "Must be between 0 and 1000 kWh.";

  const low = toNumber(v.lowConsumptionKwh);
  if (low === null) errors.lowConsumptionKwh = "Enter a number.";
  else if (low < 0) errors.lowConsumptionKwh = "Cannot be negative.";
  else if (high !== null && low >= high) errors.lowConsumptionKwh = "Must be lower than the high-consumption threshold.";

  const abnormal = toNumber(v.abnormalReadingsPerDay);
  if (abnormal === null) errors.abnormalReadingsPerDay = "Enter a number.";
  else if (!Number.isInteger(abnormal) || abnormal < 1 || abnormal > 50)
    errors.abnormalReadingsPerDay = "Use a whole number from 1 to 50.";

  const inactive = toNumber(v.inactiveMeterHours);
  if (inactive === null) errors.inactiveMeterHours = "Enter a number.";
  else if (!Number.isInteger(inactive) || inactive < 1 || inactive > 720)
    errors.inactiveMeterHours = "Use a whole number of hours from 1 to 720 (30 days).";

  if (!v.email && !v.sms && !v.inApp) errors.inApp = "Keep at least one notification channel on.";

  return errors;
}
