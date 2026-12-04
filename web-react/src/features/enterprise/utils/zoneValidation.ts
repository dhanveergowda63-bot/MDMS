import { parseCoordinate } from "../../../shared/maps/geography";
import { validateCustomerForm } from "../../zone/utils/validation";

export interface ZoneFormValues {
  name: string;
  location: string;
  pincode: string;
  description: string;
  latitude: string;
  longitude: string;
  // A new zone comes with a new zone admin account; editing a zone does not touch the admin.
  adminName: string;
  adminEmail: string;
  adminPhone: string;
}

export type ZoneFormErrors = Partial<Record<keyof ZoneFormValues, string>>;

export const emptyZoneForm: ZoneFormValues = {
  name: "",
  location: "",
  pincode: "",
  description: "",
  latitude: "",
  longitude: "",
  adminName: "",
  adminEmail: "",
  adminPhone: "",
};

function coordinateError(value: string, label: string, limit: number): string | undefined {
  if (!value.trim()) return `${label} is required`;
  const n = parseCoordinate(value);
  if (!Number.isFinite(n)) return `${label} must be a number`;
  if (Math.abs(n) > limit) return `${label} must be between -${limit} and ${limit}`;
  return undefined;
}

export function validateZone(values: ZoneFormValues, creating: boolean): ZoneFormErrors {
  const errors: ZoneFormErrors = {};

  if (!values.name.trim()) errors.name = "Zone name is required";
  else if (values.name.trim().length < 3)
    errors.name = "Zone name must be at least 3 characters";
  else if (values.name.trim().length > 100)
    errors.name = "Keep the zone name under 100 characters";

  if (!values.location.trim()) errors.location = "Location is required";
  else if (values.location.trim().length > 200)
    errors.location = "Keep the location under 200 characters";

  if (!values.pincode.trim()) errors.pincode = "Pincode is required";
  else if (!/^\d{6}$/.test(values.pincode.trim()))
    errors.pincode = "Pincode must be 6 digits";

  if (!values.description.trim())
    errors.description = "Description is required";
  else if (values.description.trim().length > 200)
    errors.description = "Keep the description under 200 characters";

  errors.latitude = coordinateError(values.latitude, "Latitude", 90);
  errors.longitude = coordinateError(values.longitude, "Longitude", 180);

  if (creating) {
    const admin = validateCustomerForm({
      name: values.adminName,
      email: values.adminEmail,
      phone: values.adminPhone,
    });
    errors.adminName = admin.name;
    errors.adminEmail = admin.email;
    errors.adminPhone = admin.phone;
  }

  // Only the fields that have a message.
  return Object.fromEntries(
    Object.entries(errors).filter(([, message]) => message),
  ) as ZoneFormErrors;
}
