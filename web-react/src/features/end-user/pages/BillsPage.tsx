import { Link } from "react-router-dom";
import { History, Info } from "lucide-react";
import DataTable from "../../../shared/components/data/DataTable";
import type { Column } from "../../../shared/components/data/DataTable";
import StatusBadge from "../../../shared/components/data/StatusBadge";
import Select from "../../../shared/components/forms/Select";
import PageHeader from "../../../shared/components/ui/PageHeader";
import { useApi } from "../../../shared/hooks/useApi";
import { useTableState } from "../../../shared/hooks/useTableState";
import { useCurrentUser } from "../../../shared/auth/auth-context";
import { errorMessage, formatCurrency, formatDate, formatKwh, formatMonth } from "../../../shared/utils/format";
import { translate as t } from "../../../shared/i18n/i18n";
import { useTranslation } from "../../../shared/i18n/useTranslation";
import { getBills } from "../services/billService";
import type { Bill, BillStatus } from "../types/endUser";

const statusOptions = [
  { value: "Pending", label: "Pending" },
  { value: "Paid", label: "Paid" },
  { value: "Overdue", label: "Overdue" },
];

// The column `key` is also the field the server sorts by.
const columns: Column<Bill>[] = [
  { key: "month", header: "Month", sortable: true, render: (b) => <strong>{formatMonth(b.month)}</strong> },
  { key: "unitsKwh", header: "Units", sortable: true, align: "right", render: (b) => formatKwh(b.unitsKwh) },
  { key: "amount", header: "Amount", sortable: true, align: "right", render: (b) => formatCurrency(b.amount) },
  { key: "dueDate", header: "Due date", sortable: true, render: (b) => formatDate(b.dueDate) },
  { key: "status", header: "Status", render: (b) => <StatusBadge status={b.status} /> },
  {
    key: "action",
    header: "Action",
    // Paid bills can only be viewed; unpaid bills can also be paid.
    // Both open Bill details, where "Pay now" lives
    render: (b) => (
      <div className="row">
        <Link to={`/user/bills/${b.id}`} className="btn btn--sm btn--secondary">
          {t("View")}
        </Link>
        {b.status !== "Paid" && (
          <Link to={`/user/bills/${b.id}/pay`} className="btn btn--sm btn--primary">
            {t("Pay")}
          </Link>
        )}
      </div>
    ),
  },
];

export default function BillsPage() {
  const customerId = useCurrentUser().id; // the logged-in customer
  useTranslation(); // re-render on a language change
  const table = useTableState({
    sort: { field: "month", direction: "desc" }, // latest first
    filters: { status: "" as BillStatus | "" },
  });

  // Everything the request depends on; when any of it changes, useApi refetches.
  const query = {
    page: table.page,
    perPage: table.pageSize,
    sort: table.sort,
    status: table.filters.status,
  };
  const bills = useApi(
    (signal) => getBills(customerId, query, signal),
    `bills:${customerId}:${JSON.stringify(query)}`,
  );

  return (
    <div className="page">
      <PageHeader
        title="My bills"
        subtitle="Your full billing history since you joined."
        actions={
          <Link to="/user/payments" className="btn btn--md btn--secondary">
            <History size={16} /> {t("Payment history")}
          </Link>
        }
      />

      <DataTable
        caption="My bills"
        columns={columns}
        rows={bills.data?.data ?? []}
        rowKey={(b) => b.id}
        loading={bills.loading}
        error={bills.error ? errorMessage(bills.error) : undefined}
        sort={table.sort}
        onSortChange={table.setSort}
        toolbar={
          <Select
            compact
            label="Status"
            placeholder="All statuses"
            options={statusOptions}
            value={table.filters.status}
            onChange={(e) => table.setFilter("status", e.target.value as BillStatus | "")}
          />
        }
        pagination={{
          page: table.page,
          pageSize: table.pageSize,
          total: bills.data?.items ?? 0,
          onPageChange: table.setPage,
        }}
        emptyTitle="No bills"
        emptyMessage={
          table.filters.status
            ? t("You have no {status} bills.", { status: t(table.filters.status).toLowerCase() })
            : "You have no bills yet."
        }
      />

      <p className="row muted">
        <Info size={16} aria-hidden="true" /> {t("All bills are generated on the 1st of every month.")}
      </p>
    </div>
  );
}
