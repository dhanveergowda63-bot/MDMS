import { formatFileDateTime as formatDateTime, formatFileMonth } from "../../../shared/utils/format";
import { recordExport } from "../../../services/auditExports";
import type { Payment } from "../types/endUser";
import { rupees } from "./billPdf";

// A receipt for one successful payment, built from the payment record (receipts are not stored).
export async function downloadReceiptPdf(payment: Payment, customerName: string): Promise<void> {
  const { jsPDF } = await import("jspdf");
  const doc = new jsPDF({ unit: "mm", format: "a4" });
  const left = 14;

  doc.setFont("helvetica", "bold");
  doc.setFontSize(18);
  doc.text("MDMS", left, 18);
  doc.setFontSize(12);
  doc.text(`Payment receipt for ${formatFileMonth(payment.billMonth)}`, left, 26);

  doc.setFont("helvetica", "normal");
  doc.setFontSize(10);
  const rows: [string, string][] = [
    ["Customer", customerName],
    ["Bill", `${payment.billId} (${formatFileMonth(payment.billMonth)})`],
    ["Amount paid", rupees(payment.amount)],
    ["Payment method", payment.method],
    ["Status", payment.status],
    ["Transaction ID", payment.transactionId ?? "-"],
    ["Paid at", formatDateTime(payment.createdAt)],
  ];
  rows.forEach(([label, value], i) => {
    const y = 38 + i * 7;
    doc.setTextColor(110);
    doc.text(label, left, y);
    doc.setTextColor(0);
    doc.text(value, left + 45, y);
  });

  doc.setFontSize(8);
  doc.setTextColor(120);
  doc.text("Demo receipt from the MDMS mock payment gateway. No real money was charged.", left, 38 + rows.length * 7 + 6);

  doc.save(`MDMS-receipt-${payment.transactionId ?? payment.id}.pdf`);
  recordExport("Pdf", "Receipt", payment.transactionId ?? payment.id);
}