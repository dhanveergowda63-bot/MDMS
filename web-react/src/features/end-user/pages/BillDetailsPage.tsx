import { useState } from "react";
import { Link, useParams } from "react-router-dom";
import { ArrowLeft, CalendarClock, CircleAlert, Download, Printer, Receipt, Wallet, Zap } from "lucide-react";
import DataTable from "../../../shared/components/data/DataTable";
import type { Column } from "../../../shared/components/data/DataTable";
import StatusBadge from "../../../shared/components/data/StatusBadge";
import EmptyState from "../../../shared/components/feedback/EmptyState";
import { useToast } from "../../../shared/components/feedback/toast-context";
import Button from "../../../shared/components/ui/Button";
import PageHeader from "../../../shared/components/ui/PageHeader";
import StatCard from "../../../shared/components/ui/StatCard";
import { useApi } from "../../../shared/hooks/useApi";
import {
  errorMessage,
  formatAmount,
  formatCurrency,
  formatDate,
  formatKwh,
  formatMonth,
  isNotFound,
} from "../../../shared/utils/format";
import { useTranslation } from "../../../shared/i18n/useTranslation";
import { getBill, getBillDays } from "../services/billService";
import { getCustomer } from "../services/meterService";
import "../components/endUser.css";
import type { BillDay } from "../types/endUser";
import { downloadBillPdf } from "../utils/billPdf";

const columns: Column<BillDay>[] = [
  { key: "date", header: "Date", render: (d) => formatDate(d.date) },
  { key: "readingKwh", header: "Meter reading", align: "right", render: (d) => formatKwh(d.readingKwh, 2) },
  { key: "consumptionKwh", header: "Consumption", align: "right", render: (d) => formatKwh(d.consumptionKwh, 2) },
  { key: "cost", header: "Cost", align: "right", render: (d) => formatAmount(d.cost) },
];

export default function BillDetailsPage() {
  // The bill id comes from the address: /user/bills/BL-0036 -> "BL-0036".
  const { billId = "" } = useParams();

  // Summary and daily rows are loaded in parallel, as one request each.
  const bill = useApi((signal) => getBill(billId, signal), `bill:${billId}`);
  const days = useApi((signal) => getBillDays(billId, signal), `billDays:${billId}`);
  
  // The customer's name for the PDF. Waits until the bill says who the customer is.
  const customerId = bill.data?.customerId;
  const customer = useApi(
    (signal) => getCustomer(customerId ?? "", signal),
    customerId ? `customer:${customerId}` : null,
  );

  const { showToast } = useToast();
  const { t } = useTranslation();
  const [downloading, setDownloading] = useState(false);

  const handleDownload = async () => {
    if (!bill.data || !days.data) return;
    setDownloading(true);
    try {
      await downloadBillPdf(bill.data, days.data, customer.data);
    } catch {
      showToast("Could not create the PDF. Please try again.", "error");
    } finally {
      setDownloading(false);
    }
  };


  const backLink = (
    <Link to="/user/bills" className="btn btn--md btn--ghost back-link no-print">
      <ArrowLeft size={16} /> {t("Back to bills")}
    </Link>
  );

  if (bill.error) {
    return (
      <div className="page">
        {backLink}
        <EmptyState
          tone="error"
          icon={<CircleAlert size={28} />}
          title={isNotFound(bill.error) ? "Bill not found" : "Could not load this bill"}
          message={
            isNotFound(bill.error) ? t("There is no bill with the id {id}.", { id: billId }) : errorMessage(bill.error)
          }
        />
      </div>
    );
  }

  const b = bill.data;
  const loading = bill.loading;
  const unpaid = b && b.status !== "Paid";
  const month = b ? formatMonth(b.month) : "";

  return (
    <div className="page">
      {backLink}

      <PageHeader
        title={b ? t("Bill for {month}", { month }) : "Bill details"}
        subtitle={b && t("Bill {id} · generated on {date}", { id: b.id, date: formatDate(b.generatedOn) })}
        actions={
          <>
            <Button
              icon={<Download size={16} />}
              onClick={handleDownload}
              disabled={loading || days.loading || !days.data || downloading}
            >
              {downloading ? t("Preparing…") : t("Download PDF")}
            </Button>

            <Button icon={<Printer size={16} />} onClick={() => window.print()} disabled={loading}>
              Print
            </Button>
            {unpaid && (
              <Link to={`/user/bills/${billId}/pay`} className="btn btn--md btn--primary">
                <Wallet size={16} /> {t("Pay {amount}", { amount: formatAmount(b?.amountDue) })}
              </Link>
            )}
          </>
        }
      />

      <div className="grid grid--stats">
        <StatCard label="Billing month" icon={<Receipt size={18} />} loading={loading} value={month} />
        <StatCard
          label="Total amount"
          icon={<Wallet size={18} />}
          loading={loading}
          value={formatCurrency(b?.amount)}
          hint={b && t("{units} used", { units: formatKwh(b.unitsKwh) })}
        />
        <StatCard
          label="Due date"
          icon={<CalendarClock size={18} />}
          loading={loading}
          value={formatDate(b?.dueDate)}
          hint={b?.paidOn && t("Paid on {date}", { date: formatDate(b.paidOn) })}
        />
        <StatCard
          label="Status"
          icon={<Zap size={18} />}
          tone={b?.status === "Overdue" ? "danger" : b?.status === "Pending" ? "warning" : "success"}
          loading={loading}
          value={b && <StatusBadge status={b.status} />}
        />
      </div>

      {b && (
        <section className="card">
          <h2 className="card__title">{t("Bill breakdown")}</h2>
          <dl className="detail-grid">
            {b.energyCharge !== null && (
              <div>
                <dt>{t("Energy charge ({units})", { units: formatKwh(b.unitsKwh, 2) })}</dt>
                <dd>{formatAmount(b.energyCharge)}</dd>
              </div>
            )}
            {b.fixedCharge !== null && (
              <div>
                <dt>{t("Fixed charge")}</dt>
                <dd>{formatAmount(b.fixedCharge)}</dd>
              </div>
            )}
            {b.taxAmount !== null && (
              <div>
                <dt>{t("Tax")}</dt>
                <dd>{formatAmount(b.taxAmount)}</dd>
              </div>
            )}
            <div>
              <dt>{t("Bill amount")}</dt>
              <dd>{formatAmount(b.amount)}</dd>
            </div>
            {b.lateFee > 0 && (
              <div>
                <dt>{t("Late fee (after {date})", { date: formatDate(b.dueDate) })}</dt>
                <dd>{formatAmount(b.lateFee)}</dd>
              </div>
            )}
            <div>
              <dt>{b.status === "Paid" ? t("Total paid") : t("Total to pay")}</dt>
              <dd>{formatAmount(b.amountDue)}</dd>
            </div>
          </dl>
          {b.energyCharge === null && (
            <p className="muted">{t("This bill was created before the tariff breakdown was stored.")}</p>
          )}
        </section>
      )}

      <DataTable
        caption={b ? t("Daily readings for {month}", { month }) : "Daily readings"}
        columns={columns}
        rows={days.data ?? []}
        rowKey={(d) => d.id}
        loading={days.loading}
        error={days.error ? errorMessage(days.error) : undefined}
        emptyTitle="No daily readings"
        emptyMessage="Daily readings are not available for this bill."
      />
    </div>
  );
}
