import { useState } from "react";
import { Link } from "react-router-dom";
import { ArrowLeft, Download } from "lucide-react";
import DataTable from "../../../shared/components/data/DataTable";
import type { Column } from "../../../shared/components/data/DataTable";
import StatusBadge from "../../../shared/components/data/StatusBadge";
import { useToast } from "../../../shared/components/feedback/toast-context";
import Button from "../../../shared/components/ui/Button";
import PageHeader from "../../../shared/components/ui/PageHeader";
import { useCurrentUser } from "../../../shared/auth/auth-context";
import { useApi } from "../../../shared/hooks/useApi";
import { errorMessage, formatAmount, formatDateTime } from "../../../shared/utils/format";
import { PAYMENT_METHODS, getMyPayments } from "../services/paymentService";
import "../components/endUser.css";
import type { Payment } from "../types/endUser";
import { downloadReceiptPdf } from "../utils/receiptPdf";
import { useTranslation } from "../../../shared/i18n/useTranslation";

export default function PaymentHistoryPage() {
  const user = useCurrentUser();
  const { showToast } = useToast();
  const { t } = useTranslation();
  const payments = useApi((signal) => getMyPayments(signal), "myPayments");
  const [downloadingId, setDownloadingId] = useState<string | null>(null);

  const handleReceipt = async (p: Payment) => {
    setDownloadingId(p.id);
    try {
      await downloadReceiptPdf(p, user.name);
    } catch {
      showToast("Could not create the receipt. Please try again.", "error");
    } finally {
      setDownloadingId(null);
    }
  };

  const columns: Column<Payment>[] = [
    { key: "createdAt", header: "Date", render: (p) => formatDateTime(p.createdAt) },
    { key: "billLabel", header: "Bill month" },
    { key: "amount", header: "Amount", align: "right", render: (p) => formatAmount(p.amount) },
    {
      key: "method",
      header: "Method",
      render: (p) => t(PAYMENT_METHODS.find((m) => m.value === p.method)?.label ?? p.method),
    },
    { key: "status", header: "Status", render: (p) => <StatusBadge status={p.status} /> },
    { key: "transactionId", header: "Transaction ID", render: (p) => <span className="mono">{p.transactionId ?? "—"}</span> },
    {
      key: "receipt",
      header: "Receipt",
      render: (p) =>
        p.status === "Success" ? (
          <Button
            size="sm"
            icon={<Download size={14} />}
            onClick={() => handleReceipt(p)}
            disabled={downloadingId === p.id}
            aria-label={t("Download receipt for {month}", { month: p.billLabel })}
          >
            {downloadingId === p.id ? t("Preparing…") : t("Receipt")}
          </Button>
        ) : null,
    },
  ];

  return (
    <div className="page">
      <Link to="/user/bills" className="btn btn--md btn--ghost back-link">
        <ArrowLeft size={16} /> {t("Back to bills")}
      </Link>
      <PageHeader title="Payment history" subtitle="Every payment attempt, newest first." />
      <DataTable
        caption="Payment history"
        columns={columns}
        rows={payments.data ?? []}
        rowKey={(p) => p.id}
        loading={payments.loading}
        error={payments.error ? errorMessage(payments.error) : undefined}
        emptyTitle="No payments yet"
        emptyMessage="Payments you make will appear here."
      />
    </div>
  );
}