import { recordExport } from "../../../services/auditExports";
import { downloadTextFile, toCsv } from "../../../shared/utils/download";
import { formatFileDateTime as formatDateTime } from "../../../shared/utils/format";
import type { UserRole } from "../../../shared/types/models";
import type { AuditLog } from "../services/auditLogManagementService";
import { roleLabels } from "./userLabels";

const roleName = (role: string) => roleLabels[role as UserRole] ?? role;
const today = () => new Date().toISOString().slice(0, 10);

export function downloadAuditCsv(logs: AuditLog[]): void {
  const csv = toCsv(
    ["Log ID", "Timestamp", "User", "Role", "Action", "Resource", "Status"],
    logs.map((l) => [l.id, l.timestamp, l.userName, roleName(l.role), l.action, l.resource, l.status]),
  );
  downloadTextFile(csv, `MDMS-audit-logs-${today()}.csv`, "text/csv;charset=utf-8");
  recordExport("Csv", "AuditLogs");
}

// `filters` describes what was exported, e.g. "Status: Failed, From 2026-11-01".
// The PDF library is loaded only when this runs.
export async function downloadAuditPdf(logs: AuditLog[], filters: string): Promise<void> {
  const [{ jsPDF }, { default: autoTable }] = await Promise.all([
    import("jspdf"),
    import("jspdf-autotable"),
  ]);

  const doc = new jsPDF({ unit: "mm", format: "a4" });
  doc.setFont("helvetica", "bold");
  doc.setFontSize(18);
  doc.text("MDMS", 14, 18);
  doc.setFontSize(12);
  doc.text("Audit logs", 14, 26);

  doc.setFont("helvetica", "normal");
  doc.setFontSize(9);
  doc.setTextColor(110);
  doc.text(`Exported on ${formatDateTime(new Date().toISOString())} - ${logs.length} entries`, 14, 33);
  doc.text(`Filters: ${filters}`, 14, 38);
  doc.setTextColor(0);

  autoTable(doc, {
    startY: 44,
    head: [["Log ID", "Timestamp", "User", "Role", "Action", "Resource", "Status"]],
    body: logs.map((l) => [
      l.id,
      formatDateTime(l.timestamp),
      l.userName,
      roleName(l.role),
      l.action,
      l.resource,
      l.status,
    ]),
    styles: { fontSize: 8, cellPadding: 1.2 },
    headStyles: { fillColor: [33, 115, 70] },
  });

  const pages = doc.getNumberOfPages();
  for (let p = 1; p <= pages; p++) {
    doc.setPage(p);
    doc.setFontSize(8);
    doc.setTextColor(120);
    doc.text(`Page ${p} of ${pages}`, 196, 290, { align: "right" });
  }

  doc.save(`MDMS-audit-logs-${today()}.pdf`);
  recordExport("Pdf", "AuditLogs");
}