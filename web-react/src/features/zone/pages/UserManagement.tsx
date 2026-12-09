import { useState } from "react";
import { Upload, UserPlus } from "lucide-react";
import PageHeader from "../../../shared/components/ui/PageHeader";
import Button from "../../../shared/components/ui/Button";
import Select from "../../../shared/components/forms/Select";
import DataTable from "../../../shared/components/data/DataTable";
import type { Column, RowAction } from "../../../shared/components/data/DataTable";
import StatusBadge from "../../../shared/components/data/StatusBadge";
import { useApi } from "../../../shared/hooks/useApi";
import { useTableState } from "../../../shared/hooks/useTableState";
import { errorMessage } from "../../../shared/utils/format";
import type { User, UserStatus } from "../../../shared/types/models";
import { useCurrentZone } from "../hooks/useCurrentZone";
import { getZoneCustomers } from "../services/customerService";
import CustomerDetailsModal from "../components/CustomerDetailsModal";
import CustomerFormModal from "../components/CustomerFormModal";
import CsvImportModal from "../components/CsvImportModal";
import StatusChangeDialog from "../components/StatusChangeDialog";
import type { StatusChangeTarget } from "../components/StatusChangeDialog";
import { useTranslation } from "../../../shared/i18n/useTranslation";

const statusOptions = [
  { value: "Active", label: "Active" },
  { value: "Deactivated", label: "Deactivated" },
];

const columns: Column<User>[] = [
  { key: "id", header: "ID", sortable: true, render: (u) => <strong>{u.id}</strong> },
  { key: "name", header: "Name", sortable: true },
  { key: "email", header: "Email", sortable: true },
  { key: "phone", header: "Phone" },
  { key: "meterCount", header: "Meters", sortable: true, align: "right", render: (u) => u.meterCount ?? 0 },
  { key: "status", header: "Status", sortable: true, render: (u) => <StatusBadge status={u.status} /> },
];

// About the person (customer account). Devices are on Meter Management.
export default function UserManagement() {
  const { zoneId, zoneName } = useCurrentZone();
  const { t } = useTranslation();
  const table = useTableState({
    sort: { field: "name", direction: "asc" },
    filters: { status: "" as UserStatus | "" },
  });
  const [viewing, setViewing] = useState<User | null>(null);
  const [adding, setAdding] = useState(false);
  const [editing, setEditing] = useState<User | null>(null);
  const [statusTarget, setStatusTarget] = useState<StatusChangeTarget | null>(null);
  const [selected, setSelected] = useState<Set<string>>(new Set());
  const [importing, setImporting] = useState(false);
  // Bumped after a save so the table reloads without a manual refresh.
  const [version, setVersion] = useState(0);

  const params = {
    page: table.page,
    pageSize: table.pageSize,
    sort: table.sort,
    search: table.debouncedSearch,
    status: table.filters.status,
  };
  const customers = useApi(
    (s) => getZoneCustomers(zoneId, params, s),
    `customers:${zoneId}:${version}:${JSON.stringify(params)}`,
  );

  const rowActions: RowAction<User>[] = [
    { label: "View", onClick: setViewing },
    { label: "Edit", onClick: setEditing },
    {
      label: (u) => (u.status === "Active" ? "Deactivate" : "Activate"),
      danger: (u) => u.status === "Active",
      onClick: (u) => setStatusTarget({ kind: "customer", ids: [u.id], name: u.name, activate: u.status !== "Active" }),
    },
  ];

  return (
    <div className="page">
      <PageHeader
        title="User management"
        subtitle={t("Customers in zone {zone}", { zone: zoneName })}
        actions={
          <>
            <Button variant="primary" icon={<UserPlus size={16} />} onClick={() => setAdding(true)}>
              Add customer
            </Button>
            <Button icon={<Upload size={16} />} onClick={() => setImporting(true)}>
              Import CSV
            </Button>
          </>
        }
      />

      <DataTable
        columns={columns}
        rows={customers.data?.data ?? []}
        rowKey={(u) => u.id}
        loading={customers.loading}
        error={customers.error ? errorMessage(customers.error) : undefined}
        sort={table.sort}
        onSortChange={table.setSort}
        search={{ value: table.search, onChange: table.setSearch, placeholder: "Search by ID, name, email or phone" }}
        toolbar={
          <>
            <Select
              compact
              label="Status"
              placeholder="All statuses"
              options={statusOptions}
              value={table.filters.status}
              onChange={(e) => table.setFilter("status", e.target.value as UserStatus | "")}
            />
            {selected.size > 0 && (
              <>
                <Button onClick={() => setStatusTarget({ kind: "customer", ids: [...selected], activate: true })}>
                  {t("Activate {count}", { count: selected.size })}
                </Button>
                <Button
                  variant="danger"
                  onClick={() => setStatusTarget({ kind: "customer", ids: [...selected], activate: false })}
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
          total: customers.data?.items ?? 0,
          onPageChange: table.setPage,
        }}
        selection={{ selected, onChange: setSelected }}
        rowActions={rowActions}
        emptyTitle="No customers found"
        emptyMessage="Try another search or status filter."
      />

      {viewing && <CustomerDetailsModal key={viewing.id} customer={viewing} onClose={() => setViewing(null)} />}
      {adding && (
        <CustomerFormModal zoneName={zoneName} onClose={() => setAdding(false)} onSaved={() => setVersion((v) => v + 1)} />
      )}
      {editing && (
        <CustomerFormModal
          key={editing.id}
          user={editing}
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
      {importing && (
        <CsvImportModal
          kind="customers"
          zoneId={zoneId}
          zoneName={zoneName}
          onClose={() => setImporting(false)}
          onImported={() => setVersion((v) => v + 1)}
        />
      )}
    </div>
  );
}
