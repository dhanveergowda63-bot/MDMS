import API from "../../../services/http";
import { V1, getJson } from "../../../services/api";
import type { Payment, PaymentMethod, PaymentStatus } from "../types/endUser";
import { monthLabel } from "./billService";

interface PaymentDto {
  id: number;
  billId: number;
  billMonth: string; // "YYYY-MM-01"
  amount: number;
  method: string;
  status: string;
  transactionId: string | null;
  message: string | null;
  createdAt: string;
}

export const PAYMENT_METHODS: { value: PaymentMethod; label: string }[] = [
  { value: "UPI", label: "UPI" },
  { value: "Card", label: "Debit / credit card" },
  { value: "NetBanking", label: "Net banking" },
];

const mapPayment = (p: PaymentDto): Payment => ({
  id: String(p.id),
  billId: String(p.billId),
  billMonth: p.billMonth.slice(0, 7),
  billLabel: monthLabel(p.billMonth),
  amount: p.amount,
  method: p.method as PaymentMethod,
  status: p.status as PaymentStatus,
  transactionId: p.transactionId,
  message: p.message,
  createdAt: p.createdAt,
});

// Pays one of the signed-in customer's bills. The server works out the amount.
// The same idempotencyKey sent twice returns the first result instead of paying twice.
// 409 = already paid.
// testOutcome (demo builds only) tells the mock bank how to answer; the API refuses it outside Development.
export const TEST_OUTCOMES = { approve: "Success", decline: "Failure" } as const;
export type TestOutcome = (typeof TEST_OUTCOMES)[keyof typeof TEST_OUTCOMES];

export async function payBill(
  billId: string,
  method: PaymentMethod,
  idempotencyKey: string,
  testOutcome?: TestOutcome,
): Promise<Payment> {
  const { data } = await API.post<PaymentDto>(`${V1}/bills/${encodeURIComponent(billId)}/payments`, {
    method,
    idempotencyKey,
    testOutcome,
  });
  return mapPayment(data);
}

// The signed-in customer's payment attempts, newest first.
export const getMyPayments = async (signal?: AbortSignal): Promise<Payment[]> =>
  (await getJson<PaymentDto[]>("/me/payments", undefined, signal)).map(mapPayment);