import { isAxiosError } from "axios";

const TIME_ZONE = "Asia/Kolkata";

const dateFormat = new Intl.DateTimeFormat("en-IN", {
  day: "2-digit",
  month: "short",
  year: "numeric",
  timeZone: TIME_ZONE,
});
const dateTimeFormat = new Intl.DateTimeFormat("en-IN", {
  day: "2-digit",
  month: "short",
  year: "numeric",
  hour: "2-digit",
  minute: "2-digit",
  timeZone: TIME_ZONE,
});
const shortDateFormat = new Intl.DateTimeFormat("en-IN", {
  day: "2-digit",
  month: "short",
  timeZone: TIME_ZONE,
});

// Billing months are calendar dates ("2026-11-01"), not instants, so they are read as UTC.
const monthFormat = new Intl.DateTimeFormat("en-IN", {
  month: "long",
  year: "numeric",
  timeZone: "UTC",
});

const EMPTY = "—";

// "2026-11-01" -> "November 2026"
export const formatMonth = (isoDate: string): string =>
  monthFormat.format(new Date(`${isoDate.slice(0, 10)}T00:00:00Z`));

export const formatDate = (iso: string | null | undefined): string =>
  iso ? dateFormat.format(new Date(iso)) : EMPTY;

export const formatDateTime = (iso: string | null | undefined): string =>
  iso ? dateTimeFormat.format(new Date(iso)) : EMPTY;

export const formatShortDate = (iso: string): string =>
  shortDateFormat.format(new Date(iso));

export const formatNumber = (value: number, maxDigits = 1): string =>
  value.toLocaleString("en-IN", { maximumFractionDigits: maxDigits });

export const formatKwh = (value: number | null | undefined, maxDigits = 1): string =>
  value === null || value === undefined ? EMPTY : `${formatNumber(value, maxDigits)} kWh`;

const currencyFormat = new Intl.NumberFormat("en-IN", {
  style: "currency",
  currency: "INR",
  maximumFractionDigits: 0,
});

// 1319 -> "₹1,319"
export const formatCurrency = (value: number | null | undefined): string =>
  value === null || value === undefined ? EMPTY : currencyFormat.format(value);

// 1276.8 -> "₹1,276.80" (exact amounts: payments and receipts)
export const formatAmount = (value: number | null | undefined): string =>
  value === null || value === undefined
    ? EMPTY
    : `₹${value.toLocaleString("en-IN", { minimumFractionDigits: 2, maximumFractionDigits: 2 })}`;


export const formatPercent = (value: number): string =>
  `${value > 0 ? "+" : ""}${value.toFixed(1)}%`;

export function errorMessage(error: unknown): string {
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
