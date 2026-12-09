import { useState } from "react";
import { FileSpreadsheet, FileText } from "lucide-react";
import Button from "../../../shared/components/ui/Button";
import { useToast } from "../../../shared/components/feedback/toast-context";
import { downloadAuditCsv, downloadAuditPdf } from "../utils/auditExport";
import PageHeader from "../../../shared/components/ui/PageHeader";
import Select from "../../../shared/components/forms/Select";
import DataTable from "../../../shared/components/data/DataTable";
import type { Column } from "../../../shared/components/data/DataTable";
import StatusBadge from "../../../shared/components/data/StatusBadge";
import { useApi } from "../../../shared/hooks/useApi";
import { useTableState } from "../../../shared/hooks/useTableState";
import { errorMessage, formatDateTime } from "../../../shared/utils/format";
import { roleLabels } from "../utils/userLabels";
import type { UserRole } from "../../../shared/types/models";
import { getAllAuditLogs, getAuditLogs, getAuditUsers } from "../services/auditLogManagementService";
import type { AuditLog, AuditStatus } from "../services/auditLogManagementService";
import { translate } from "../../../shared/i18n/i18n";
import { useTranslation } from "../../../shared/i18n/useTranslation";

const statusOptions = [
  { value: "Success", label: "Success" },
  { value: "Failed", label: "Failed" },
];

const columns: Column<AuditLog>[] = [
  { key: "id", header: "Log ID", sortable: true, render: (l) => <strong>{l.id}</strong> },
  { key: "timestamp", header: "Timestamp", sortable: true, render: (l) => formatDateTime(l.timestamp) },
  {
    key: "userName",
    header: "User",
    sortable: true,
    render: (l) => (
      <>
        {l.userName} <span className="muted">({translate(roleLabels[l.role as UserRole] ?? l.role)})</span>
      </>
    ),
  },
  { key: "action", header: "Action", sortable: true },
  { key: "resource", header: "Resource", sortable: true },
  { key: "status", header: "Status", sortable: true, render: (l) => <StatusBadge status={l.status} /> },
];

export default function AuditLogsPage() {
  const table = useTableState({
    sort: { field: "timestamp", direction: "desc" },
    filters: { userId: "", status: "" as AuditStatus | "", from: "", to: "" },
  });

  const params = {
    page: table.page,
    pageSize: table.pageSize,
    sort: table.sort,
    search: table.debouncedSearch,
    userId: table.filters.userId,
    status: table.filters.status,
    from: table.filters.from,
    to: table.filters.to,
  };
  const logs = useApi((s) => getAuditLogs(params, s), `ent-audit:${JSON.stringify(params)}`);
  const users = useApi(getAuditUsers, "ent-audit-users");
  
  const { showToast } = useToast();
  const { t } = useTranslation();
  const [exporting, setExporting] = useState<"csv" | "pdf" | null>(null);

  // Exports every entry matching the current filters and search, not just this page.
  const exportLogs = async (format: "csv" | "pdf") => {
    setExporting(format);
    try {
      const all = await getAllAuditLogs(params);
      if (all.length === 0) {
        showToast("No entries match these filters, so there is nothing to export.", "error");
        return;
      }
      if (format === "csv") {
        downloadAuditCsv(all);
      } else {
        const userName = users.data?.find((u) => u.id === params.userId)?.name;
        const parts = [
          userName && `User: ${userName}`,
          params.status && `Status: ${params.status}`,
          params.from && `From ${params.from}`,
          params.to && `To ${params.to}`,
          params.search && `Search: "${params.search}"`,
        ].filter(Boolean);
        await downloadAuditPdf(all, parts.length > 0 ? parts.join(", ") : "none (all entries)");
      }
      showToast(t("Exported {count} log entries as {format}.", { count: all.length, format: format.toUpperCase() }), "success");
    } catch {
      showToast("Could not export the audit logs. Please try again.", "error");
    } finally {
      setExporting(null);
    }
  };

  return (
    <div className="page">
      <PageHeader
        title="Audit logs"
        subtitle="Who did what, across all zones"
        actions={
          <>
            <Button
              icon={<FileSpreadsheet size={16} />}
              onClick={() => exportLogs("csv")}
              disabled={exporting !== null}
            >
              {exporting === "csv" ? "Exporting…" : "Export CSV"}
            </Button>
            <Button
              variant="primary"
              icon={<FileText size={16} />}
              onClick={() => exportLogs("pdf")}
              disabled={exporting !== null}
            >
              {exporting === "pdf" ? "Exporting…" : "Export PDF"}
            </Button>
          </>
        }
      />
      <DataTable
        caption="Audit logs"
        columns={columns}
        rows={logs.data?.data ?? []}
        rowKey={(l) => l.id}
        loading={logs.loading}
        error={logs.error ? errorMessage(logs.error) : undefined}
        sort={table.sort}
        onSortChange={table.setSort}
        search={{
          value: table.search,
          onChange: table.setSearch,
          placeholder: "Search by log ID, user, action or resource",
        }}
        toolbar={
          <>
            <Select
              compact
              label="User"
              placeholder="All users"
              options={(users.data ?? []).map((u) => ({ value: u.id, label: u.name }))}
              value={table.filters.userId}
              onChange={(e) => table.setFilter("userId", e.target.value)}
            />
            <Select
              compact
              label="Status"
              placeholder="All statuses"
              options={statusOptions}
              value={table.filters.status}
              onChange={(e) => table.setFilter("status", e.target.value as AuditStatus | "")}
            />
            <label className="row">
              <span className="muted">{t("From")}</span>
              <input
                type="date"
                className="field__input"
                value={table.filters.from}
                max={table.filters.to || undefined}
                onChange={(e) => table.setFilter("from", e.target.value)}
              />
            </label>
            <label className="row">
              <span className="muted">{t("To")}</span>
              <input
                type="date"
                className="field__input"
                value={table.filters.to}
                min={table.filters.from || undefined}
                onChange={(e) => table.setFilter("to", e.target.value)}
              />
            </label>
          </>
        }
        pagination={{
          page: table.page,
          pageSize: table.pageSize,
          total: logs.data?.items ?? 0,
          onPageChange: table.setPage,
        }}
        emptyTitle="No log entries"
        emptyMessage="No entries match these filters."
      />
    </div>
  );
}