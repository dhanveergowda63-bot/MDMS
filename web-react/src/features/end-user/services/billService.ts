import { getAll, getJson, getPage, sortFields, toSort } from "../../../services/api";
import type { PagedResult } from "../../../services/api";
import type { Paginated, SortState } from "../../../shared/types/api";
import type { Bill, BillDay, BillStatus } from "../types/endUser";

export interface BillListQuery {
  page: number;
  perPage: number;
  sort?: SortState; // default: newest month first
  status?: BillStatus | ""; // "" means all statuses
}

interface BillDto {
  id: number;
  customerId: number;
  customerName: string;
  month: string; // first day of the month, "YYYY-MM-01"
  unitsKwh: number;
  amount: number;
  energyCharge: number | null;
  fixedCharge: number | null;
  taxAmount: number | null;
  lateFee: number;
  amountDue?: number;
  generatedOn: string;
  dueDate: string;
  status: string;
  paidOn: string | null;
}

interface BillDetailsDto {
  bill: BillDto;
  days: { day: string; meterNumber: string; readingKwh: number; consumptionKwh: number; cost: number }[];
}

const BILL_SORTS = sortFields({
  month: "month",
  unitsKwh: "unitsKwh",
  amount: "amount",
  dueDate: "dueDate",
  status: "status",
  paidOn: "paidOn",
});

// "2026-11-01" -> "Nov 2026"
export const monthLabel = (month: string) =>
  new Date(`${month}T00:00:00Z`).toLocaleDateString("en-GB", { month: "short", year: "numeric", timeZone: "UTC" });

const mapBill = (b: BillDto): Bill => ({
  id: String(b.id),
  customerId: String(b.customerId),
  zoneId: "", // not part of the bill API; no page reads it
  month: b.month.slice(0, 7),
  label: monthLabel(b.month),
  unitsKwh: b.unitsKwh,
  amount: b.amount,
  energyCharge: b.energyCharge ?? null,
  fixedCharge: b.fixedCharge ?? null,
  taxAmount: b.taxAmount ?? null,
  lateFee: b.lateFee ?? 0,
  amountDue: b.amountDue ?? b.amount,
  generatedOn: b.generatedOn,
  dueDate: b.dueDate,
  status: b.status as BillStatus,
  paidOn: b.paidOn,
});

// One page of a customer's bills (Bills & Payments table).
// Filtering, sorting and paging all happen on the server.
export const getBills = (
  customerId: string,
  query: BillListQuery,
  signal?: AbortSignal,
): Promise<Paginated<Bill>> =>
  getPage(
    "/bills",
    {
      customerId,
      status: query.status,
      sort: toSort(query.sort ?? { field: "month", direction: "desc" }, BILL_SORTS),
      page: query.page,
      pageSize: query.perPage,
    },
    mapBill,
    signal,
  );

// The latest `count` bills, oldest first (dashboard cards and Year chart).
export const getRecentBills = async (
  customerId: string,
  count: number,
  signal?: AbortSignal,
): Promise<Bill[]> => {
  const res = await getJson<PagedResult<BillDto>>(
    "/bills",
    { customerId, sort: "-month", pageSize: count },
    signal,
  );
  return res.items.map(mapBill).reverse();
};

// Bills that still have to be paid (outstanding balance).
export const getUnpaidBills = async (customerId: string, signal?: AbortSignal): Promise<Bill[]> => {
  const [pending, overdue] = await Promise.all([
    getAll<BillDto>("/bills", { customerId, status: "Pending" }, signal),
    getAll<BillDto>("/bills", { customerId, status: "Overdue" }, signal),
  ]);
  return [...pending, ...overdue].map(mapBill);
};

// The most recent payment, or null if the customer never paid.
export const getLastPaidBill = async (
  customerId: string,
  signal?: AbortSignal,
): Promise<Bill | null> => {
  const res = await getJson<PagedResult<BillDto>>(
    "/bills",
    { customerId, status: "Paid", sort: "-paidOn", pageSize: 1 },
    signal,
  );
  return res.items[0] ? mapBill(res.items[0]) : null;
};

const getDetails = (billId: string, signal?: AbortSignal) =>
  getJson<BillDetailsDto>(`/bills/${encodeURIComponent(billId)}`, undefined, signal);

// A single bill (Bill details summary).
export const getBill = async (billId: string, signal?: AbortSignal) => mapBill((await getDetails(billId, signal)).bill);

// Every day inside a bill, in date order (Bill details table).
export const getBillDays = async (billId: string, signal?: AbortSignal): Promise<BillDay[]> =>
  (await getDetails(billId, signal)).days.map((d) => ({
    id: `${billId}-${d.day}-${d.meterNumber}`,
    billId,
    meterId: d.meterNumber,
    date: d.day,
    readingKwh: d.readingKwh,
    consumptionKwh: d.consumptionKwh,
    cost: d.cost,
  }));
