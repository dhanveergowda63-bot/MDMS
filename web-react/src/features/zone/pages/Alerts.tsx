import { useState } from "react";
import { Link, useNavigate } from "react-router-dom";
import PageHeader from "../../../shared/components/ui/PageHeader";
import DataTable from "../../../shared/components/data/DataTable";
import type { Column, RowAction } from "../../../shared/components/data/DataTable";
import StatusBadge from "../../../shared/components/data/StatusBadge";
import { useApi } from "../../../shared/hooks/useApi";
import { useTableState } from "../../../shared/hooks/useTableState";
import { errorMessage, formatDateTime } from "../../../shared/utils/format";
import { formatAlertValue } from "../../../shared/utils/alertValue";
import type { Alert, AlertSeverity, AlertStatus } from "../../../shared/types/models";
import { useCurrentZone } from "../hooks/useCurrentZone";
import { translate } from "../../../shared/i18n/i18n";
import { useTranslation } from "../../../shared/i18n/useTranslation";

import AlertDialog from "../components/AlertDialog";
import type { AlertDialogTarget } from "../components/AlertDialog";
import AlertFilters from "../components/AlertFilters";
import { canTransition, getZoneAlerts } from "../services/alertService";

const columns: Column<Alert>[] = [
  { key: "id", header: "Alert ID", sortable: true, render: (a) => <strong>{a.id}</strong> },
  { key: "type", header: "Type", sortable: true, render: (a) => translate(a.type) },
  {
    key: "meterId",
    header: "Meter",
    sortable: true,
    render: (a) => (
      <Link to={`/zone/meters/${encodeURIComponent(a.meterId)}`} className="link">
        {a.meterId}
      </Link>
    ),
  },
  { key: "observedValue", header: "Measured", align: "right", render: (a) => formatAlertValue(a.type, a.observedValue) },
  { key: "threshold", header: "Threshold", align: "right", render: (a) => formatAlertValue(a.type, a.threshold) },
  { key: "severity", header: "Severity", sortable: true, render: (a) => <StatusBadge status={a.severity} /> },
  { key: "status", header: "Status", sortable: true, render: (a) => <StatusBadge status={a.status} /> },
  { key: "createdAt", header: "Raised", sortable: true, render: (a) => formatDateTime(a.createdAt) },
];

export default function Alerts() {
  const navigate = useNavigate();
  const [target, setTarget] = useState<AlertDialogTarget>();
  const [revision, setRevision] = useState(0);
  const { zoneId, zoneName } = useCurrentZone();
  const { t } = useTranslation();
  const table = useTableState({
    sort: { field: "createdAt", direction: "desc" },
    filters: { severity: "" as AlertSeverity | "", status: "" as AlertStatus | "Unresolved" | "", type: "", meterId: "" },
  });

  const params = {
    page: table.page,
    pageSize: table.pageSize,
    sort: table.sort,
    search: table.debouncedSearch,
    severity: table.filters.severity,
    status: table.filters.status,
    type: table.filters.type,
    meterId: table.filters.meterId,
  };
  const alerts = useApi((s) => getZoneAlerts(zoneId, params, s), `alerts:${zoneId}:${revision}:${JSON.stringify(params)}`);

  const rowActions: RowAction<Alert>[] = [
    { label: "Alert details", onClick: (alert) => setTarget({ alert }) },
    { label: "Acknowledge alert", hidden: (alert) => !canTransition(alert.status, "acknowledge"),
      onClick: (alert) => setTarget({ alert, transition: "acknowledge" }) },
    { label: "Resolve alert", hidden: (alert) => !canTransition(alert.status, "resolve"),
      onClick: (alert) => setTarget({ alert, transition: "resolve" }) },
    { label: "View meter", onClick: (a) => navigate(`/zone/meters/${encodeURIComponent(a.meterId)}`) },
  ];

  return (
    <div className="page">
      <PageHeader title="Alerts" subtitle={t("Alerts raised by meters in zone {zone}", { zone: zoneName })} />
      <DataTable
        columns={columns}
        rows={alerts.data?.data ?? []}
        rowKey={(a) => a.id}
        loading={alerts.loading}
        error={alerts.error ? errorMessage(alerts.error) : undefined}
        sort={table.sort}
        onSortChange={table.setSort}
        search={{ value: table.search, onChange: table.setSearch, placeholder: "Search by alert ID, meter or type" }}
        toolbar={
          <>
            <AlertFilters zoneId={zoneId} filters={table.filters} setFilters={table.setFilters} />
          </>
        }
        pagination={{
          page: table.page,
          pageSize: table.pageSize,
          total: alerts.data?.items ?? 0,
          onPageChange: table.setPage,
        }}
        rowActions={rowActions}
        emptyTitle="No alerts"
        emptyMessage="No alerts match these filters."
      />
      {target && (
        <AlertDialog target={target} onClose={() => setTarget(undefined)} onSaved={() => {
          setTarget(undefined);
          setRevision((value) => value + 1);
        }} />
      )}
    </div>
  );
}
