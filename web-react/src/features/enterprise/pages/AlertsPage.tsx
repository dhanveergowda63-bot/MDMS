import { useState } from "react";
import { Link, useNavigate } from "react-router-dom";
import PageHeader from "../../../shared/components/ui/PageHeader";
import Select from "../../../shared/components/forms/Select";
import DataTable from "../../../shared/components/data/DataTable";
import type {
  Column,
  RowAction,
} from "../../../shared/components/data/DataTable";
import StatusBadge from "../../../shared/components/data/StatusBadge";
import { useApi } from "../../../shared/hooks/useApi";
import { useTableState } from "../../../shared/hooks/useTableState";
import { errorMessage, formatDateTime } from "../../../shared/utils/format";
import { formatAlertValue } from "../../../shared/utils/alertValue";
import type {
  Alert,
  AlertSeverity,
  AlertStatus,
} from "../../../shared/types/models";
import { getZoneOptions } from "../services/meterManagementService";
import { translate } from "../../../shared/i18n/i18n";
import { useTranslation } from "../../../shared/i18n/useTranslation";

import AlertDialog from "../../zone/components/AlertDialog";
import type { AlertDialogTarget } from "../../zone/components/AlertDialog";
import AlertFilters from "../../zone/components/AlertFilters";
import { canTransition, getZoneAlerts } from "../../zone/services/alertService";

const columns: Column<Alert>[] = [
  {
    key: "id",
    header: "Alert ID",
    sortable: true,
    render: (a) => <strong>{a.id}</strong>,
  },
  { key: "type", header: "Type", sortable: true, render: (a) => translate(a.type) },
  { key: "meterId", header: "Meter", sortable: true, render: (a) => <Link to={`/enterprise/meters/${encodeURIComponent(a.meterId)}`} className="link">{a.meterId}</Link> },
  {
    key: "zoneName",
    header: "Zone",
    sortable: true,
    render: (a) => (
      <Link to={`/enterprise/zones/${a.zoneId}`} className="link">
        {a.zoneName}
      </Link>
    ),
  },
  {
    key: "observedValue",
    header: "Measured",
    align: "right",
    render: (a) => formatAlertValue(a.type, a.observedValue),
  },
  {
    key: "threshold",
    header: "Threshold",
    align: "right",
    render: (a) => formatAlertValue(a.type, a.threshold),
  },
  {
    key: "severity",
    header: "Severity",
    sortable: true,
    render: (a) => <StatusBadge status={a.severity} />,
  },
  {
    key: "status",
    header: "Status",
    sortable: true,
    render: (a) => <StatusBadge status={a.status} />,
  },
  {
    key: "createdAt",
    header: "Raised",
    sortable: true,
    render: (a) => formatDateTime(a.createdAt),
  },
];

export default function AlertsPage() {
  const navigate = useNavigate();
  const [target, setTarget] = useState<AlertDialogTarget>();
  const [revision, setRevision] = useState(0);
  useTranslation(); // re-render on a language change
  const table = useTableState({
    sort: { field: "createdAt", direction: "desc" },
    filters: {
      zoneId: "",
      severity: "" as AlertSeverity | "",
      status: "" as AlertStatus | "Unresolved" | "",
      type: "",
      meterId: "",
    },
  });

  const params = {
    page: table.page,
    pageSize: table.pageSize,
    sort: table.sort,
    search: table.debouncedSearch,
    zoneId: table.filters.zoneId,
    severity: table.filters.severity,
    status: table.filters.status,
    type: table.filters.type,
    meterId: table.filters.meterId,
  };
  const alerts = useApi(
    (s) => getZoneAlerts(params.zoneId, params, s),
    `ent-alerts:${revision}:${JSON.stringify(params)}`,
  );
  const zones = useApi(getZoneOptions, "ent-zone-options");

  const rowActions: RowAction<Alert>[] = [
    { label: "Alert details", onClick: (alert) => setTarget({ alert }) },
    { label: "Acknowledge alert", hidden: (alert) => !canTransition(alert.status, "acknowledge"),
      onClick: (alert) => setTarget({ alert, transition: "acknowledge" }) },
    { label: "Resolve alert", hidden: (alert) => !canTransition(alert.status, "resolve"),
      onClick: (alert) => setTarget({ alert, transition: "resolve" }) },
    {
      label: "View zone",
      onClick: (a) => navigate(`/enterprise/zones/${a.zoneId}`),
    },
  ];

  return (
    <div className="page">
      <PageHeader
        title="Alerts"
        subtitle="Alerts raised by meters in all zones"
      />
      <DataTable
        caption="Alerts from all zones"
        columns={columns}
        rows={alerts.data?.data ?? []}
        rowKey={(a) => a.id}
        loading={alerts.loading}
        error={alerts.error ? errorMessage(alerts.error) : undefined}
        sort={table.sort}
        onSortChange={table.setSort}
        search={{
          value: table.search,
          onChange: table.setSearch,
          placeholder: "Search by alert ID, meter, type or zone",
        }}
        toolbar={
          <>
            <Select
              compact
              label="Zone"
              placeholder="All zones"
              options={(zones.data ?? []).map((z) => ({
                value: z.id,
                label: z.name,
              }))}
              value={table.filters.zoneId}
              onChange={(e) => table.setFilters({ zoneId: e.target.value, meterId: "" })}
            />
            <AlertFilters zoneId={params.zoneId} filters={table.filters} setFilters={table.setFilters} />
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
