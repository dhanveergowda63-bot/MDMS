import API from "../../../services/http";
import { getJson, V1 } from "../../../services/api";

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

// POST /api/v1/bills/generate: bills every customer for a finished month; already billed ones are skipped.
export const generateBills = async (year: number, month: number) =>
  (await API.post<GenerateBillsResult>(`${V1}/bills/generate`, { year, month })).data;

// POST /api/v1/bills/process-due: marks past-due bills overdue (late fee) and sends due-soon reminders.
export const processDueBills = async () =>
  (await API.post<ProcessDueBillsResult>(`${V1}/bills/process-due`)).data;
