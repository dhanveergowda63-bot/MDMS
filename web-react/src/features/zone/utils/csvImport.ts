import type { TariffCategory, User } from "../../../shared/types/models";
import { validateCustomerForm, validateMeterForm } from "./validation";

// CSV import for the Zone admin: parse the file, check every row, report errors per row.
// Pure functions: no requests here; the modal passes in what it already knows.

export type ImportKind = "meters" | "customers";

export const IMPORT_COLUMNS: Record<ImportKind, string[]> = {
  meters: ["meterNumber", "ownerEmail", "address", "tariffCategory", "installedDate"],
  customers: ["name", "email", "phone"],
};

export const IMPORT_EXAMPLE: Record<ImportKind, string[]> = {
  meters: ["M-2001", "aatmaja.ahuja10@example.com", "12 Beach Road, Mangalore", "Domestic", "2026-11-01"],
  customers: ["Asha Rao", "asha.rao@example.com", "+91 9876543210"],
};

export const MAX_IMPORT_ROWS = 200;

const TARIFFS: TariffCategory[] = ["Domestic", "Commercial", "Industrial"];

// Type aliases (not interfaces) so rows can be shown generically as Record<string, string>.
export type MeterImportValues = {
  meterNumber: string;
  ownerId: string;
  ownerEmail: string;
  address: string;
  tariffCategory: string;
  installedDate: string;
};

export type CustomerImportValues = {
  name: string;
  email: string;
  phone: string;
};

export interface ImportRow<T> {
  line: number; // line in the file (header is line 1)
  values: T;
  errors: string[];
}

export interface ParsedImport<T> {
  fileErrors: string[]; // problems with the whole file (missing columns, too many rows)
  rows: ImportRow<T>[];
}

// RFC 4180: commas, quoted cells, "" inside quotes, CRLF or LF line ends.
export function parseCsv(text: string): string[][] {
  const rows: string[][] = [];
  let row: string[] = [];
  let cell = "";
  let quoted = false;
  const src = text.replace(/^\uFEFF/, ""); // Excel saves UTF-8 CSV with a byte order mark

  for (let i = 0; i < src.length; i++) {
    const ch = src[i];
    if (quoted) {
      if (ch === '"' && src[i + 1] === '"') {
        cell += '"';
        i++;
      } else if (ch === '"') quoted = false;
      else cell += ch;
    } else if (ch === '"') quoted = true;
    else if (ch === ",") {
      row.push(cell);
      cell = "";
    } else if (ch === "\n" || ch === "\r") {
      if (ch === "\r" && src[i + 1] === "\n") i++;
      row.push(cell);
      rows.push(row);
      row = [];
      cell = "";
    } else cell += ch;
  }
  if (cell !== "" || row.length > 0) {
    row.push(cell);
    rows.push(row);
  }
  // Blank lines (e.g. at the end of the file) are not rows.
  return rows.filter((r) => r.some((c) => c.trim() !== ""));
}

// Header -> column index, or the list of missing columns.
function readHeader(header: string[], kind: ImportKind) {
  const names = header.map((h) => h.trim().toLowerCase());
  const index: Record<string, number> = {};
  const missing: string[] = [];
  for (const col of IMPORT_COLUMNS[kind]) {
    const at = names.indexOf(col.toLowerCase());
    if (at === -1) missing.push(col);
    else index[col] = at;
  }
  return { index, missing };
}

function readRows(text: string, kind: ImportKind) {
  const all = parseCsv(text);
  if (all.length === 0) return { fileErrors: ["The file is empty."], cells: [] as Record<string, string>[] };

  const { index, missing } = readHeader(all[0], kind);
  if (missing.length > 0)
    return { fileErrors: [`Missing column(s): ${missing.join(", ")}. Use the template.`], cells: [] };

  const data = all.slice(1);
  if (data.length === 0) return { fileErrors: ["The file has a header but no rows."], cells: [] };
  if (data.length > MAX_IMPORT_ROWS)
    return { fileErrors: [`Import at most ${MAX_IMPORT_ROWS} rows at a time (this file has ${data.length}).`], cells: [] };

  const cells = data.map((r) =>
    Object.fromEntries(IMPORT_COLUMNS[kind].map((col) => [col, (r[index[col]] ?? "").trim()])),
  );
  return { fileErrors: [], cells };
}

const messages = (errors: Record<string, string | undefined>) => Object.values(errors).filter((e): e is string => !!e);

export function checkMeterImport(
  text: string,
  known: { meterNumbers: Set<string>; customersByEmail: Map<string, User> },
): ParsedImport<MeterImportValues> {
  const { fileErrors, cells } = readRows(text, "meters");
  const seen = new Set<string>();

  const rows = cells.map((c, i): ImportRow<MeterImportValues> => {
    const email = c.ownerEmail.toLowerCase();
    const owner = known.customersByEmail.get(email);
    const values: MeterImportValues = {
      meterNumber: c.meterNumber.toUpperCase(),
      ownerId: owner?.id ?? "",
      ownerEmail: email,
      address: c.address,
      tariffCategory: c.tariffCategory,
      installedDate: c.installedDate,
    };

    const tariffOk = TARIFFS.includes(values.tariffCategory as TariffCategory);
    const dateOk = /^\d{4}-\d{2}-\d{2}$/.test(values.installedDate) && !Number.isNaN(Date.parse(values.installedDate));

    const errors = messages(
      validateMeterForm({
        meterId: values.meterNumber,
        ownerId: values.ownerId || "?", // owner errors are reported below with the email
        address: values.address,
        // Wrong values (not missing ones) get CSV-specific messages below instead.
        tariffCategory: tariffOk || !values.tariffCategory ? (values.tariffCategory as TariffCategory | "") : "Domestic",
        installedDate: dateOk || !values.installedDate ? values.installedDate : "0001-01-01",
        latitude: "",
        longitude: "",
      }),
    );
    if (values.tariffCategory && !tariffOk) errors.push(`Tariff must be one of: ${TARIFFS.join(", ")}.`);
    if (!email) errors.push("Owner email is required.");
    else if (!owner) errors.push(`No customer with the email ${email} in this zone.`);
    else if (owner.status !== "Active") errors.push(`The owner ${email} is deactivated.`);
    if (values.installedDate && !dateOk) errors.push("Installed date must be YYYY-MM-DD.");
    if (known.meterNumbers.has(values.meterNumber)) errors.push(`Meter ${values.meterNumber} already exists.`);
    else if (seen.has(values.meterNumber)) errors.push(`Meter ${values.meterNumber} is in the file twice.`);
    seen.add(values.meterNumber);

    return { line: i + 2, values, errors: [...new Set(errors)] };
  });

  return { fileErrors, rows };
}

export function checkCustomerImport(text: string, known: { emails: Set<string> }): ParsedImport<CustomerImportValues> {
  const { fileErrors, cells } = readRows(text, "customers");
  const seen = new Set<string>();

  const rows = cells.map((c, i): ImportRow<CustomerImportValues> => {
    const values: CustomerImportValues = { name: c.name, email: c.email.toLowerCase(), phone: c.phone };
    const errors = messages(validateCustomerForm(values));
    if (known.emails.has(values.email)) errors.push(`A user with the email ${values.email} already exists.`);
    else if (values.email && seen.has(values.email)) errors.push(`The email ${values.email} is in the file twice.`);
    seen.add(values.email);
    return { line: i + 2, values, errors };
  });

  return { fileErrors, rows };
}
