import { useState } from "react";
import { useNavigate } from "react-router-dom";
import PageHeader from "../../../shared/components/ui/PageHeader";
import Button from "../../../shared/components/ui/Button";
import Select from "../../../shared/components/forms/Select";
import MeterTable from "../../../shared/components/meters/MeterTable";
import type { RowAction } from "../../../shared/components/data/DataTable";
import ChartCard from "../../../shared/components/charts/ChartCard";
import ConsumptionChart from "../../../shared/components/charts/ConsumptionChart";
import { useApi } from "../../../shared/hooks/useApi";
import { useTableState } from "../../../shared/hooks/useTableState";
import { errorMessage } from "../../../shared/utils/format";
import type { Meter, MeterStatus } from "../../../shared/types/models";
import {
  getAllMeters,
  getConsumptionByZone,
  getZoneOptions,
} from "../services/meterManagementService";
import MeterFormModal from "../../zone/components/MeterFormModal";
import StatusChangeDialog from "../../zone/components/StatusChangeDialog";
import type { StatusChangeTarget } from "../../zone/components/StatusChangeDialog";

import { useTranslation } from "../../../shared/i18n/useTranslation";

const CHART_DAYS = 30;

const statusOptions = [
  { value: "Active", label: "Active" },
  { value: "Pending", label: "Pending" },
  { value: "Deactivated", label: "Deactivated" },
];

export default function MeterManagementPage() {
  const navigate = useNavigate();
  const { t } = useTranslation();
  const table = useTableState({
    sort: { field: "id", direction: "asc" },
    filters: { status: "" as MeterStatus | "", zoneId: "" },
  });
  const [editing, setEditing] = useState<Meter | null>(null);
  const [statusTarget, setStatusTarget] = useState<StatusChangeTarget | null>(null);
  const [selected, setSelected] = useState<Set<string>>(new Set());
  // Bumped after a save so the table reloads without a manual refresh.
  const [version, setVersion] = useState(0);

  const params = {
    page: table.page,
    pageSize: table.pageSize,
    sort: table.sort,
    search: table.debouncedSearch,
    status: table.filters.status,
    zoneId: table.filters.zoneId,
  };
  const meters = useApi((s) => getAllMeters(params, s), `ent-meters:${version}:${JSON.stringify(params)}`);
  const zones = useApi(getZoneOptions, "ent-zone-options");
  const consumption = useApi((s) => getConsumptionByZone(CHART_DAYS, s), `ent-consumption:${CHART_DAYS}`);

  const zoneOptions = (zones.data ?? []).map((z) => ({ value: z.id, label: z.name }));

  // The enterprise edits and (de)activates meters but does not add them (zone admins do).
  const rowActions: RowAction<Meter>[] = [
    { label: "View meter details", onClick: (m) => navigate(`/enterprise/meters/${encodeURIComponent(m.id)}`) },
    { label: "View zone", onClick: (m) => navigate(`/enterprise/zones/${m.zoneId}`) },
    { label: "Edit", onClick: setEditing },
    {
      label: (m) => (m.status === "Active" ? "Deactivate" : "Activate"),
      danger: (m) => m.status === "Active",
      onClick: (m) => setStatusTarget({ kind: "meter", ids: [m.id], name: m.ownerName, activate: m.status !== "Active" }),
    },
  ];

  return (
    <div className="page">
      <PageHeader title="Meter management" subtitle="Meters across all zones" />

      <ChartCard
        title="Consumption by zone"
        subtitle={t("Total kWh, last {days} days", { days: CHART_DAYS })}
        height="clamp(220px, 30dvh, 280px)"
        loading={consumption.loading}
        error={consumption.error ? errorMessage(consumption.error) : undefined}
        empty={(consumption.data ?? []).length === 0}
      >
        <ConsumptionChart
          data={consumption.data ?? []}
          xKey="zone"
          series={[{ key: "kwh", name: "Consumption" }]}
          type="bar"
        />
      </ChartCard>

      <MeterTable
        caption="Meters in all zones"
        showZone
        rows={meters.data?.data ?? []}
        loading={meters.loading}
        error={meters.error ? errorMessage(meters.error) : undefined}
        sort={table.sort}
        onSortChange={table.setSort}
        search={{
          value: table.search,
          onChange: table.setSearch,
          placeholder: "Search by meter ID, owner or zone",
        }}
        toolbar={
          <>
            <Select
              compact
              label="Zone"
              placeholder="All zones"
              options={zoneOptions}
              value={table.filters.zoneId}
              onChange={(e) => table.setFilter("zoneId", e.target.value)}
            />
            <Select
              compact
              label="Status"
              placeholder="All statuses"
              options={statusOptions}
              value={table.filters.status}
              onChange={(e) => table.setFilter("status", e.target.value as MeterStatus | "")}
            />
            {selected.size > 0 && (
              <>
                <Button onClick={() => setStatusTarget({ kind: "meter", ids: [...selected], activate: true })}>
                  {t("Activate {count}", { count: selected.size })}
                </Button>
                <Button
                  variant="danger"
                  onClick={() => setStatusTarget({ kind: "meter", ids: [...selected], activate: false })}
                >
                  {t("Deactivate {count}", { count: selected.size })}
                </Button>
              </>
            )}
          </>
        }
        pagination={{
          page: table.page,
          pageSize: table.pageSize,
          total: meters.data?.items ?? 0,
          onPageChange: table.setPage,
        }}
        selection={{ selected, onChange: setSelected }}
        rowActions={rowActions}
        emptyMessage="Try another search, zone or status filter."
      />

      {editing && (
        <MeterFormModal
          key={editing.id}
          zoneId={editing.zoneId}
          zoneName={editing.zoneName}
          meter={editing}
          onClose={() => setEditing(null)}
          onSaved={() => setVersion((v) => v + 1)}
        />
      )}
      <StatusChangeDialog
        target={statusTarget}
        onClose={() => setStatusTarget(null)}
        onDone={() => {
          setSelected(new Set());
          setVersion((v) => v + 1);
        }}
      />
    </div>
  );
}
