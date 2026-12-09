import { useState } from "react";
import { Link, useNavigate, useSearchParams } from "react-router-dom";
import { FileSpreadsheet, FileText, Plus, Upload } from "lucide-react";
import PageHeader from "../../../shared/components/ui/PageHeader";
import Button from "../../../shared/components/ui/Button";
import Select from "../../../shared/components/forms/Select";
import MeterTable from "../../../shared/components/meters/MeterTable";
import type { RowAction } from "../../../shared/components/data/DataTable";
import { useApi } from "../../../shared/hooks/useApi";
import { useTableState } from "../../../shared/hooks/useTableState";
import { hasCoordinates } from "../../../shared/maps/geography";
import { errorMessage } from "../../../shared/utils/format";
import type { Meter, MeterStatus } from "../../../shared/types/models";
import { useToast } from "../../../shared/components/feedback/toast-context";
import { downloadTextFile, toCsv } from "../../../shared/utils/download";
import { useCurrentZone } from "../hooks/useCurrentZone";
import { getAllZoneMeters, getZoneMeters } from "../services/meterService";
import MeterFormModal from "../components/MeterFormModal";
import CsvImportModal from "../components/CsvImportModal";
import StatusChangeDialog from "../components/StatusChangeDialog";
import type { StatusChangeTarget } from "../components/StatusChangeDialog";
import { useTranslation } from "../../../shared/i18n/useTranslation";
import { recordExport } from "../../../services/auditExports";

const statusOptions = [
  { value: "Active", label: "Active" },
  { value: "Pending", label: "Pending" },
  { value: "Deactivated", label: "Deactivated" },
];

export default function MeterManagement() {
  const navigate = useNavigate();
  const [searchParams, setSearchParams] = useSearchParams();
  const { zoneId, zoneName, zone } = useCurrentZone();
  const zoneCenter = zone && hasCoordinates(zone) ? zone : undefined;

  const table = useTableState({
    sort: { field: "id", direction: "asc" },
    filters: { status: "" as MeterStatus | "" },
  });
  const [selected, setSelected] = useState<Set<string>>(new Set());
  const [editing, setEditing] = useState<Meter | null>(null);
  const [statusTarget, setStatusTarget] = useState<StatusChangeTarget | null>(null);
  const [importing, setImporting] = useState(false);
  // Bumped after a save so the table reloads without a manual refresh.
  const [version, setVersion] = useState(0);
  const [lastSaved, setLastSaved] = useState<string>();
  const refreshMeters = () => setVersion((v) => v + 1);
  const meterSaved = (saved: Meter) => {
    setLastSaved(saved.id);
    refreshMeters();
  };

  // "Add meter" on the dashboard links here with ?add=1
  const adding = searchParams.get("add") === "1";
  const closeAdd = () =>
    setSearchParams(
      (p) => {
        p.delete("add");
        return p;
      },
      { replace: true },
    );

  const params = {
    page: table.page,
    pageSize: table.pageSize,
    sort: table.sort,
    search: table.debouncedSearch,
    status: table.filters.status,
  };
  const meters = useApi((s) => getZoneMeters(zoneId, params, s), `meters:${zoneId}:${version}:${JSON.stringify(params)}`);
  
  const { showToast } = useToast();
  const { t } = useTranslation();
  const [exporting, setExporting] = useState(false);

  // Exports every meter matching the current search and filter, not just this page.
  const exportCsv = async () => {
    setExporting(true);
    try {
      const rows = await getAllZoneMeters(zoneId, params);
      if (rows.length === 0) {
        showToast("No meters match these filters, so there is nothing to export.", "error");
        return;
      }
      const csv = toCsv(
        ["Meter ID", "Owner", "Address", "Status", "Tariff", "Installed", "Last reading (kWh)", "Last reading at"],
        rows.map((m) => [
          m.id,
          m.ownerName,
          m.address,
          m.status,
          m.tariffCategory,
          m.installedDate,
          m.lastReadingKwh,
          m.lastReadingAt,
        ]),
      );
      const today = new Date().toISOString().slice(0, 10);
      downloadTextFile(csv, `MDMS-meters-${zoneId}-${today}.csv`, "text/csv;charset=utf-8");
      recordExport("Csv", "Meters", String(zoneId));
      showToast(t("Exported {count} meters.", { count: rows.length }), "success");
    } catch {
      showToast("Could not export the meters. Please try again.", "error");
    } finally {
      setExporting(false);
    }
  };

  const rowActions: RowAction<Meter>[] = [
    { label: "View details", onClick: (m) => navigate(`/zone/meters/${m.id}`) },
    { label: "Edit", onClick: (m) => setEditing(m) },
    {
      label: (m) => (m.status === "Active" ? "Deactivate" : "Activate"),
      danger: (m) => m.status === "Active",
      onClick: (m) =>
        setStatusTarget({ kind: "meter", ids: [m.id], name: m.ownerName, activate: m.status !== "Active" }),
    },
  ];

  return (
    <div className="page">
      <PageHeader
        title="Meter management"
        subtitle={t("Devices in zone {zone}", { zone: zoneName })}
        actions={
          <>
            <Button
              variant="primary"
              icon={<Plus size={16} />}
              onClick={() =>
                setSearchParams(
                  (p) => {
                    p.set("add", "1");
                    return p;
                  },
                  { replace: true },
                )
              }
            >
              Add meter
            </Button>
            <Button icon={<Upload size={16} />} onClick={() => setImporting(true)}>
              Import CSV
            </Button>
            <Button icon={<FileSpreadsheet size={16} />} onClick={exportCsv} disabled={exporting}>
              {exporting ? t("Exporting…") : t("Export CSV")}
            </Button>
            <Button icon={<FileText size={16} />} onClick={() => navigate("/zone/reports")}>
              Generate report
            </Button>
          </>
        }
      />

      <MeterTable
        rows={meters.data?.data ?? []}
        loading={meters.loading}
        error={
          meters.error
            ? `${lastSaved ? `${t("Meter {id} was saved.", { id: lastSaved })} ` : ""}${t("The meter list could not be refreshed.")} ${t(errorMessage(meters.error))}`
            : undefined
        }
        meterLink={(m) => `/zone/meters/${encodeURIComponent(m.id)}`}
        sort={table.sort}
        onSortChange={table.setSort}
        search={{ value: table.search, onChange: table.setSearch, placeholder: "Search by meter ID or owner" }}
        toolbar={
          <>
            <Select
              compact
              label="Status"
              placeholder="All statuses"
              options={statusOptions}
              value={table.filters.status}
              onChange={(e) => table.setFilter("status", e.target.value as MeterStatus | "")}
            />
            {Boolean(meters.error) && <Button size="sm" onClick={refreshMeters}>Retry meter list</Button>}
            {lastSaved && <Link className="link" to={`/zone/meters/${encodeURIComponent(lastSaved)}`}>{t("View {id}", { id: lastSaved })}</Link>}
            {selected.size > 0 && (
              <>
                <Button
                  onClick={() => setStatusTarget({ kind: "meter", ids: [...selected], activate: true })}
                >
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
        emptyMessage="Try another search or status filter."
      />

      {adding && (
        <MeterFormModal zoneId={zoneId} zoneName={zoneName} zoneCenter={zoneCenter} onClose={closeAdd} onSaved={meterSaved} />
      )}
      {editing && (
        <MeterFormModal
          key={editing.id}
          zoneId={zoneId}
          zoneName={zoneName}
          zoneCenter={zoneCenter}
          meter={editing}
          onClose={() => setEditing(null)}
          onSaved={meterSaved}
        />
      )}
      <StatusChangeDialog
        target={statusTarget}
        onClose={() => setStatusTarget(null)}
        onDone={() => {
          setSelected(new Set());
          refreshMeters();
        }}
      />
      {importing && (
        <CsvImportModal
          kind="meters"
          zoneId={zoneId}
          zoneName={zoneName}
          onClose={() => setImporting(false)}
          onImported={refreshMeters}
        />
      )}
    </div>
  );
}
