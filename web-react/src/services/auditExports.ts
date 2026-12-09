import API from "./http";
import { V1 } from "./api";

export type ExportResource = "AuditLogs" | "Meters" | "Users" | "Report" | "Bill" | "Receipt";

// CSV and PDF files are built in the browser, so each download is reported to the API for the audit log.
// Never throws: a failed audit call must not spoil a download the user already has.
export function recordExport(format: "Csv" | "Pdf", resource: ExportResource, resourceId?: string): void {
  API.post(`${V1}/audit-logs/exports`, { format, resource, resourceId: resourceId?.slice(0, 64) }).catch(() => undefined);
}
