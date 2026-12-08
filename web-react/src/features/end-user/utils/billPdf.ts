import type { User } from "../../../shared/types/models";
import { formatFileDate as formatDate, formatFileMonth, formatPdfAmount } from "../../../shared/utils/format";
import { recordExport } from "../../../services/auditExports";
import type { Bill, BillDay } from "../types/endUser";


// Kept for receiptPdf; the currency follows the Enterprise settings.
export const rupees = formatPdfAmount;
const kwh = (value: number) => `${value.toFixed(2)} kWh`;


// The PDF library is loaded only when this runs, so pages that never download stay fast.
export async function downloadBillPdf(bill: Bill, days: BillDay[], customer?: User): Promise<void> {
  const [{ jsPDF }, { default: autoTable }] = await Promise.all([
    import("jspdf"),
    import("jspdf-autotable"),
  ]);

  const doc = new jsPDF({ unit: "mm", format: "a4" });
  const left = 14;

  // Heading
  doc.setFont("helvetica", "bold");
  doc.setFontSize(18);
  doc.text("MDMS", left, 18);
  doc.setFontSize(12);
  doc.text(`Electricity bill for ${formatFileMonth(bill.month)}`, left, 26);

  // Summary: two columns of label and value
  doc.setFont("helvetica", "normal");
  doc.setFontSize(10);
  const summary: [string, string][] = [
    ["Bill number", bill.id],
    ["Customer", customer ? `${customer.name} (${bill.customerId})` : bill.customerId],
    ["Meter", days[0]?.meterId ?? "-"],
    ["Generated on", formatDate(bill.generatedOn)],
    ["Due date", formatDate(bill.dueDate)],
    ["Status", bill.paidOn ? `${bill.status} on ${formatDate(bill.paidOn)}` : bill.status],
    ["Units used", kwh(bill.unitsKwh)],
  ];
  // Amounts go in a second column, so the daily table still fits on one page.
  const amounts: [string, string][] = [];
  if (bill.energyCharge !== null) amounts.push(["Energy charge", rupees(bill.energyCharge)]);
  if (bill.fixedCharge !== null) amounts.push(["Fixed charge", rupees(bill.fixedCharge)]);
  if (bill.taxAmount !== null) amounts.push(["Tax", rupees(bill.taxAmount)]);
  amounts.push(["Bill amount", rupees(bill.amount)]);
  if (bill.lateFee > 0) amounts.push(["Late fee", rupees(bill.lateFee)]);
  amounts.push([bill.status === "Paid" ? "Total paid" : "Total to pay", rupees(bill.amountDue)]);
  const printColumn = (rows: [string, string][], x: number) =>
    rows.forEach(([label, value], i) => {
      const y = 36 + i * 6;
      doc.setTextColor(110);
      doc.text(label, x, y);
      doc.setTextColor(0);
      doc.text(value, x + 40, y);
    });
  printColumn(summary, left);
  printColumn(amounts, left + 100);

  // One row per day, with the totals at the bottom
  const totalKwh = days.reduce((sum, d) => sum + d.consumptionKwh, 0);
  const totalCost = days.reduce((sum, d) => sum + d.cost, 0);
  autoTable(doc, {
    startY: 36 + Math.max(summary.length, amounts.length) * 6 + 4,
    head: [["Date", "Meter reading", "Consumption", "Cost"]],
    body: days.map((d) => [formatDate(d.date), kwh(d.readingKwh), kwh(d.consumptionKwh), rupees(d.cost)]),
    foot: [["Total", "", kwh(totalKwh), rupees(totalCost)]],
    // Compact rows, so a whole month (31 days) fits on one A4 page.
    styles: { fontSize: 8.5, cellPadding: 1.2 },
    headStyles: { fillColor: [33, 115, 70] },
    footStyles: { fillColor: [235, 235, 235], textColor: 0 },
    columnStyles: { 1: { halign: "right" }, 2: { halign: "right" }, 3: { halign: "right" } },
  });

  // Page numbers on every page
  const pages = doc.getNumberOfPages();
  for (let p = 1; p <= pages; p++) {
    doc.setPage(p);
    doc.setFontSize(8);
    doc.setTextColor(120);
    doc.text(`Page ${p} of ${pages}`, 196, 290, { align: "right" });
  }

  doc.save(`MDMS-bill-${bill.id}-${bill.month}.pdf`);
  recordExport("Pdf", "Bill", bill.id);
}