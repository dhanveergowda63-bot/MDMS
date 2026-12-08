import API from "../../../services/http";
import { getJson, V1 } from "../../../services/api";
import { formatMonth } from "../../../shared/utils/format";

// GET /api/v1/bills/summary: one month's bills by status and money (Enterprise).
export interface BillMonthSummary {
  month: string; // "2026-11-01"
  bills: number;
  pending: number;
  paid: number;
  overdue: number;
  billed: number; // amount + late fee of all bills
  collected: number; // paid bills
  outstanding: number; // pending + overdue bills
}

export interface GenerateBillsResult {
  created: number;
  skipped: number;
}

export interface ProcessDueBillsResult {
  overdue: number;
  reminded: number;
}

export const getBillMonthSummary = (year: number, month: number, signal?: AbortSignal) =>
  getJson<BillMonthSummary>("/bills/summary", { year, month }, signal);

// The dashboard shows the last finished month, or the month before it while the last one is not billed yet.
export async function getLatestBillSummary(signal?: AbortSignal): Promise<BillMonthSummary> {
  const [last, previous] = finishedMonths(2).map((m) => m.value.split("-").map(Number));
  const summary = await getBillMonthSummary(last[0], last[1], signal);
  return summary.bills > 0 ? summary : getBillMonthSummary(previous[0], previous[1], signal);
}

// POST /api/v1/bills/generate: bills every customer for a finished month; already billed ones are skipped.
export const generateBills = async (year: number, month: number) =>
  (await API.post<GenerateBillsResult>(`${V1}/bills/generate`, { year, month })).data;

// POST /api/v1/bills/process-due: marks past-due bills overdue (late fee) and sends due-soon reminders.
export const processDueBills = async () =>
  (await API.post<ProcessDueBillsResult>(`${V1}/bills/process-due`)).data;

// The last `count` finished months in India time, newest first: { value: "2026-11", label: "November 2026" }.
export function finishedMonths(count: number) {
  const parts = new Intl.DateTimeFormat("en-CA", {
    timeZone: "Asia/Kolkata",
    year: "numeric",
    month: "2-digit",
  }).formatToParts(new Date());
  let year = Number(parts.find((p) => p.type === "year")?.value);
  let month = Number(parts.find((p) => p.type === "month")?.value);

  const months = [];
  for (let i = 0; i < count; i++) {
    month -= 1;
    if (month === 0) {
      month = 12;
      year -= 1;
    }
    const value = `${year}-${String(month).padStart(2, "0")}`;
    months.push({ value, label: formatMonth(`${value}-01`) });
  }
  return months;
}
