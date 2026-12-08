import type { TimeRange } from "../../../shared/components/charts/TimeRangeToggle";
import type { Meter, User } from "../../../shared/types/models";
import { formatDate, formatMonth, formatShortDate } from "../../../shared/utils/format";
import { translate as t } from "../../../shared/i18n/i18n";
import type { Bill, Payment } from "../types/endUser";
import { addDays, monthStart, today, weekOfMonth } from "../utils/dates";
import { getLastPaidBill, getRecentBills, getUnpaidBills } from "./billService";
import { getMyPayments } from "./paymentService";
import {
  getCustomer,
  getCustomerMeters,
  getDailyReadings,
  getHourlyReadings,
  getLatestReading,
} from "./meterService";

// The newest successful payment. Bills paid before online payments existed (seed data)
// have no payment record, so their paid date is used instead.
export interface LastPayment {
  amount: number;
  date: string; // ISO date or date-time
  method: string | null; // null for bills paid before online payments
}


export interface DashboardSummary {
  customer: User;
  meter: Meter; // the meter shown as the data source
  latestReadingDate: string; // the newest day with data, "YYYY-MM-DD"
  monthToDateKwh: number; // usage from the 1st of that month to that day
  currentBill: Bill | null; // the newest bill
  unpaidBills: Bill[]; // Pending and Overdue, oldest first
  lastPayment: LastPayment | null;
}

// Everything the dashboard needs except the chart, loaded in parallel.
export async function getDashboardSummary(
  customerId: string,
  signal?: AbortSignal,
): Promise<DashboardSummary> {
  const [customer, meters, recentBills, unpaid, lastPaidBill, payments] = await Promise.all([
    getCustomer(customerId, signal),
    getCustomerMeters(customerId, signal),
    getRecentBills(customerId, 1, signal),
    getUnpaidBills(customerId, signal),
    getLastPaidBill(customerId, signal),
    getMyPayments(signal),
  ]);

  const meter = meters.find((m) => m.status === "Active") ?? meters[0];
  if (!meter) throw new Error("This customer has no meter yet.");

  // The data ends on the newest reading, so "this month" is measured up to it.
  const latest = await getLatestReading(meter.id, signal);
  const latestReadingDate = latest?.date ?? today();
  const monthReadings = await getDailyReadings(
    meter.id,
    monthStart(latestReadingDate),
    latestReadingDate,
    signal,
  );

  return {
    customer,
    meter,
    latestReadingDate,
    monthToDateKwh: monthReadings.reduce((sum, r) => sum + r.consumptionKwh, 0),
    currentBill: recentBills[0] ?? null,
    unpaidBills: [...unpaid].sort((a, b) => a.month.localeCompare(b.month)),
    lastPayment: latestPayment(payments, lastPaidBill),
  };
}

export interface ConsumptionPoint {
  label: string;
  kwh: number;
}

export interface ConsumptionSeries {
  description: string; // what the chart shows, e.g. "Hourly usage on 24 Nov 2026"
  points: ConsumptionPoint[];
}

// Chart data for one time range, ending at `endDate`:
// day = per hour, week = per day (7 days), month = per week, year = per bill month.
export async function getConsumptionSeries(
  range: TimeRange,
  customerId: string,
  meterId: string,
  endDate: string,
  signal?: AbortSignal,
): Promise<ConsumptionSeries> {
  switch (range) {
    case "day": {
      const hours = await getHourlyReadings(meterId, endDate, signal);
      return {
        description: t("Hourly usage on {date}", { date: formatDate(endDate) }),
        points: hours.map((h) => ({ label: h.hour, kwh: h.consumptionKwh })),
      };
    }
    case "week": {
      const startDate = addDays(endDate, -6);
      const days = await getDailyReadings(meterId, startDate, endDate, signal);
      return {
        description: t("Daily usage, {from} to {to}", { from: formatShortDate(startDate), to: formatShortDate(endDate) }),
        points: days.map((d) => ({ label: formatShortDate(d.date), kwh: d.consumptionKwh })),
      };
    }
    case "month": {
      const days = await getDailyReadings(meterId, monthStart(endDate), endDate, signal);
      const weeks = Array.from({ length: weekOfMonth(endDate) }, (_, i) => ({
        label: t("Week {n}", { n: i + 1 }),
        kwh: 0,
      }));
      for (const d of days) weeks[weekOfMonth(d.date) - 1].kwh += d.consumptionKwh;
      return {
        description: t("Weekly usage, {from} to {to}", {
          from: formatShortDate(monthStart(endDate)),
          to: formatShortDate(endDate),
        }),
        points: weeks,
      };
    }
    case "year": {
      const bills = await getRecentBills(customerId, 12, signal);
      return {
        description: "Monthly usage from your last 12 bills",
        points: bills.map((b) => ({ label: formatMonth(b.month), kwh: b.unitsKwh })),
      };
    }
  }
}


function latestPayment(payments: Payment[], lastPaidBill: Bill | null): LastPayment | null {
  // getMyPayments is newest first.
  const online = payments.find((p) => p.status === "Success");
  if (online) return { amount: online.amount, date: online.createdAt, method: online.method };
  if (lastPaidBill?.paidOn) return { amount: lastPaidBill.amountDue, date: lastPaidBill.paidOn, method: null };
  return null;
}
