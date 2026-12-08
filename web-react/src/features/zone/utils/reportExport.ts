import { recordExport } from "../../../services/auditExports";
import { downloadTextFile, toCsv } from "../../../shared/utils/download";
import { formatFileDate as formatDate, formatFileKwh as formatKwh, formatPercent } from "../../../shared/utils/format";
import type { DailyValue, SeriesSummary, WeekRow } from "./consumption";

// Everything shown on the Reports page for the chosen dates and meter.
export interface ZoneReport {
  zoneName: string;
  scopeLabel: string; // "all meters" or "meter M-1004"
  from: string; // YYYY-MM-DD
  to: string; // YYYY-MM-DD
  days: DailyValue[];
  summary: SeriesSummary;
  weeks: WeekRow[];
}

// "Mangalore", all meters, 1-30 Nov -> "MDMS-report-mangalore-all-meters-2026-11-01-to-2026-11-30"
function fileName(r: ZoneReport, extension: string): string {
  const slug = (s: string) => s.toLowerCase().replace(/[^a-z0-9]+/g, "-").replace(/(^-|-$)/g, "");
  return `MDMS-report-${slug(r.zoneName)}-${slug(r.scopeLabel)}-${r.from}-to-${r.to}.${extension}`;
}

// One row per day. Numbers stay numbers, so Excel can add them up.
export function downloadReportCsv(r: ZoneReport): void {
  const csv = toCsv(
    ["Date", "Zone", "Meters", "Consumption (kWh)"],
    r.days.map((d) => [d.date, r.zoneName, r.scopeLabel, d.kwh]),
  );
  downloadTextFile(csv, fileName(r, "csv"), "text/csv;charset=utf-8");
  recordExport("Csv", "Report", r.zoneName);
}

// Summary, weekly table and daily table as a real PDF.
// The PDF library is loaded only when this runs, so the Reports page stays fast.
export async function downloadReportPdf(r: ZoneReport): Promise<void> {
  const [{ jsPDF }, { default: autoTable }] = await Promise.all([
    import("jspdf"),
    import("jspdf-autotable"),
  ]);

  const doc = new jsPDF({ unit: "mm", format: "a4" });
  const left = 14;

  doc.setFont("helvetica", "bold");
  doc.setFontSize(18);
  doc.text("MDMS", left, 18);
  doc.setFontSize(12);
  doc.text(`Zone report: ${r.zoneName}`, left, 26);

  doc.setFont("helvetica", "normal");
  doc.setFontSize(10);
  const summary: [string, string][] = [
    ["Meters", r.scopeLabel],
    ["Period", `${formatDate(r.from)} to ${formatDate(r.to)} (${r.days.length} days)`],
    ["Generated on", formatDate(new Date().toISOString())],
    ["Total consumption", formatKwh(r.summary.total, 0)],
    ["Average per day", formatKwh(r.summary.averagePerDay)],
    ["Peak day", r.summary.peak ? `${formatKwh(r.summary.peak.kwh)} on ${formatDate(r.summary.peak.date)}` : "-"],
    ["Lowest day", r.summary.lowest ? `${formatKwh(r.summary.lowest.kwh)} on ${formatDate(r.summary.lowest.date)}` : "-"],
  ];
  summary.forEach(([label, value], i) => {
    const y = 36 + i * 6;
    doc.setTextColor(110);
    doc.text(label, left, y);
    doc.setTextColor(0);
    doc.text(value, left + 40, y);
  });

  const tableStyle = {
    styles: { fontSize: 8.5, cellPadding: 1.2 },
    headStyles: { fillColor: [33, 115, 70] as [number, number, number] },
  };

  autoTable(doc, {
    ...tableStyle,
    startY: 36 + summary.length * 6 + 4,
    head: [["Week", "Days", "Total", "Average / day", "Change vs previous"]],
    body: r.weeks.map((w) => [
      `${formatDate(w.from)} to ${formatDate(w.to)}`,
      w.days,
      formatKwh(w.total),
      formatKwh(w.averagePerDay),
      w.changePercent === null ? "-" : formatPercent(w.changePercent),
    ]),
    columnStyles: { 1: { halign: "right" }, 2: { halign: "right" }, 3: { halign: "right" }, 4: { halign: "right" } },
  });

  autoTable(doc, {
    ...tableStyle,
    // Start just below the weekly table; autoTable moves to a new page when needed.
    startY: (doc as unknown as { lastAutoTable: { finalY: number } }).lastAutoTable.finalY + 8,
    head: [["Date", "Consumption"]],
    body: r.days.map((d) => [formatDate(d.date), formatKwh(d.kwh, 2)]),
    columnStyles: { 1: { halign: "right" } },
  });

  const pages = doc.getNumberOfPages();
  for (let p = 1; p <= pages; p++) {
    doc.setPage(p);
    doc.setFontSize(8);
    doc.setTextColor(120);
    doc.text(`Page ${p} of ${pages}`, 196, 290, { align: "right" });
  }

  doc.save(fileName(r, "pdf"));
  recordExport("Pdf", "Report", r.zoneName);
}
