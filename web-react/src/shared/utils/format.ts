import { isAxiosError } from "axios";

// Localisation (S4): time zone and currency come from the Enterprise settings.
// configureFormatting() runs once after login (useLocalisation) and again when an
// Enterprise user saves the settings. Until then the defaults below are used.
// The locale follows the UI language (shared/i18n): "en-IN" gives "12 Dec 2026",
// "hi-IN" gives "12 दिस॰ 2026", "kn-IN" gives "12 ಡಿಸೆಂ 2026".
export interface FormatSettings {
  timeZone: string;
  currency: string;
}

export const DEFAULT_FORMAT_SETTINGS: FormatSettings = { timeZone: "Asia/Kolkata", currency: "INR" };
let LOCALE = "en-IN";

// A wrong value saved in the settings must not break every page: fall back to the default.
function safeTimeZone(timeZone: string): string {
  try {
    new Intl.DateTimeFormat(LOCALE, { timeZone });
    return timeZone;
  } catch {
    return DEFAULT_FORMAT_SETTINGS.timeZone;
  }
}
function safeCurrency(currency: string): string {
  try {
    new Intl.NumberFormat(LOCALE, { style: "currency", currency });
    return currency;
  } catch {
    return DEFAULT_FORMAT_SETTINGS.currency;
  }
}

function buildFormatters({ timeZone, currency }: FormatSettings, locale = LOCALE) {
  const timeOptions = {
    day: "2-digit", month: "short", year: "numeric", hour: "2-digit", minute: "2-digit", timeZone,
  } as const;
  return {
    date: new Intl.DateTimeFormat(locale, { day: "2-digit", month: "short", year: "numeric", timeZone }),
    dateTime: new Intl.DateTimeFormat(locale, timeOptions),
    dateTimeWithSeconds: new Intl.DateTimeFormat(locale, { ...timeOptions, second: "2-digit" }),
    shortDate: new Intl.DateTimeFormat(locale, { day: "2-digit", month: "short", timeZone }),
    // Date-only values ("2026-12-12": due dates, bill days) are calendar days, not moments,
    // so they are shown as they are, whatever the time zone.
    dayOnly: new Intl.DateTimeFormat(locale, { day: "2-digit", month: "short", year: "numeric", timeZone: "UTC" }),
    shortDayOnly: new Intl.DateTimeFormat(locale, { day: "2-digit", month: "short", timeZone: "UTC" }),
    month: new Intl.DateTimeFormat(locale, { month: "short", year: "numeric", timeZone: "UTC" }),
    currency: new Intl.NumberFormat(locale, { style: "currency", currency, maximumFractionDigits: 0 }),
    amount: new Intl.NumberFormat(locale, {
      style: "currency",
      currency,
      minimumFractionDigits: 2,
      maximumFractionDigits: 2,
    }),
  };
}

let current: FormatSettings = DEFAULT_FORMAT_SETTINGS;
let formatters = buildFormatters(current);
// Downloaded PDFs and CSVs stay in English: jsPDF's built-in font cannot draw Hindi or Kannada.
const FILE_LOCALE = "en-IN";
let fileFormatters = buildFormatters(current, FILE_LOCALE);

export function configureFormatting(settings: Partial<FormatSettings>): void {
  current = {
    timeZone: safeTimeZone(settings.timeZone ?? DEFAULT_FORMAT_SETTINGS.timeZone),
    currency: safeCurrency(settings.currency ?? DEFAULT_FORMAT_SETTINGS.currency),
  };
  formatters = buildFormatters(current);
  fileFormatters = buildFormatters(current, FILE_LOCALE);
}

export const formatSettings = (): FormatSettings => current;

// Called by shared/i18n when the user changes the language.
export function setFormatLocale(locale: string): void {
  if (locale === LOCALE) return;
  LOCALE = locale;
  formatters = buildFormatters(current);
}


const EMPTY = "—";
const DATE_ONLY = /^\d{4}-\d{2}-\d{2}$/;
const utcDay = (iso: string) => new Date(`${iso}T00:00:00Z`);

export const formatDate = (iso: string | null | undefined): string => {
  if (!iso) return EMPTY;
  return DATE_ONLY.test(iso) ? formatters.dayOnly.format(utcDay(iso)) : formatters.date.format(new Date(iso));
};

export const formatDateTime = (iso: string | null | undefined, seconds = false): string =>
  iso ? (seconds ? formatters.dateTimeWithSeconds : formatters.dateTime).format(new Date(iso)) : EMPTY;

export const formatShortDate = (iso: string): string =>
  DATE_ONLY.test(iso) ? formatters.shortDayOnly.format(utcDay(iso)) : formatters.shortDate.format(new Date(iso));

// "2026-11-01" or "2026-11" -> "Nov 2026" (billing and report months)
export const formatMonth = (month: string): string => formatters.month.format(utcDay(`${month.slice(0, 7)}-01`));

export const formatNumber = (value: number, maxDigits = 1): string =>
  value.toLocaleString(LOCALE, { maximumFractionDigits: maxDigits });

export const formatKwh = (value: number | null | undefined, maxDigits = 1): string =>
  value === null || value === undefined ? EMPTY : `${formatNumber(value, maxDigits)} kWh`;

// 1319 -> "₹1,319" (the symbol follows the currency setting)
export const formatCurrency = (value: number | null | undefined): string =>
  value === null || value === undefined ? EMPTY : formatters.currency.format(value);

// 1276.8 -> "₹1,276.80" (exact amounts: payments, receipts, daily costs)
export const formatAmount = (value: number | null | undefined): string =>
  value === null || value === undefined ? EMPTY : formatters.amount.format(value);

// For PDFs: jsPDF's built-in font has no ₹ sign, so "Rs. 1,276.80" (or "USD 1,276.80").
export const formatPdfAmount = (value: number): string =>
  `${current.currency === "INR" ? "Rs." : current.currency} ${value.toLocaleString(FILE_LOCALE, {
    minimumFractionDigits: 2,
    maximumFractionDigits: 2,
  })}`;

// Dates for downloaded PDFs and CSVs: always English ("12 Dec 2026"), whatever the UI language.
export const formatFileDate = (iso: string | null | undefined): string => {
  if (!iso) return EMPTY;
  return DATE_ONLY.test(iso) ? fileFormatters.dayOnly.format(utcDay(iso)) : fileFormatters.date.format(new Date(iso));
};

export const formatFileMonth = (month: string): string =>
  fileFormatters.month.format(utcDay(`${month.slice(0, 7)}-01`));

export const formatFileDateTime =(iso: string | null | undefined): string =>
  iso ? fileFormatters.dateTime.format(new Date(iso)) : EMPTY;

export const formatFileKwh = (value: number | null | undefined, maxDigits = 1): string =>
  value === null || value === undefined
    ? EMPTY
    : `${value.toLocaleString(FILE_LOCALE, { maximumFractionDigits: maxDigits })} kWh`;

export const formatPercent = (value: number): string =>
  `${value > 0 ? "+" : ""}${value.toFixed(1)}%`;

export const REQUEST_TIMEOUT_MESSAGE = "The request timed out.";

export function errorMessage(error: unknown): string {
  if (error instanceof Error && error.message === REQUEST_TIMEOUT_MESSAGE) return REQUEST_TIMEOUT_MESSAGE;
  if (isAxiosError(error)) {
    // No response: the API is down, or it failed with a 500 (in Development the error page drops the CORS headers).
    if (!error.response)
      return "Cannot reach the API. Is the backend running on port 5184? If it is, check its terminal for an error.";
    if (error.response.status === 404) return "The requested record was not found.";
    // ProblemDetails from the API: field errors first, then detail or title.
    const problem = error.response.data as { title?: string; detail?: string; errors?: Record<string, string[]> } | undefined;
    const fieldErrors = problem?.errors ? Object.values(problem.errors).flat() : [];
    if (fieldErrors.length > 0) return fieldErrors.join(" ");
    if (problem?.detail) return problem.detail;
    if (problem?.title && error.response.status < 500) return problem.title;
    return `The server returned an error (${error.response.status}).`;
  }
  return "Something went wrong while loading data.";
}

export const isNotFound = (error: unknown): boolean =>
  isAxiosError(error) && error.response?.status === 404;
