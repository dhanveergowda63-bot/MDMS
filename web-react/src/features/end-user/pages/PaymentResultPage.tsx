import { useState } from "react";
import { Link, useParams } from "react-router-dom";
import { CircleAlert, CircleCheck, CircleX, Download } from "lucide-react";
import StatusBadge from "../../../shared/components/data/StatusBadge";
import EmptyState from "../../../shared/components/feedback/EmptyState";
import Loader from "../../../shared/components/feedback/Loader";
import { useToast } from "../../../shared/components/feedback/toast-context";
import Button from "../../../shared/components/ui/Button";
import PageHeader from "../../../shared/components/ui/PageHeader";
import { useCurrentUser } from "../../../shared/auth/auth-context";
import { useApi } from "../../../shared/hooks/useApi";
import { errorMessage, formatAmount, formatDateTime } from "../../../shared/utils/format";
import { getMyPayments } from "../services/paymentService";
import "../components/endUser.css";
import { downloadReceiptPdf } from "../utils/receiptPdf";
import { useTranslation } from "../../../shared/i18n/useTranslation";

export default function PaymentResultPage() {
  const { paymentId = "" } = useParams();
  const user = useCurrentUser();
  const { showToast } = useToast();
  const { t } = useTranslation();
  const payments = useApi((signal) => getMyPayments(signal), `myPayments:${paymentId}`);
  const [downloading, setDownloading] = useState(false);

  if (payments.loading) return <Loader label="Loading payment…" />;

  const payment = payments.data?.find((p) => p.id === paymentId);
  if (payments.error || !payment) {
    return (
      <div className="page">
        <EmptyState
          tone="error"
          icon={<CircleAlert size={28} />}
          title="Payment not found"
          message={payments.error ? errorMessage(payments.error) : "This payment does not exist."}
          action={<Link to="/user/bills" className="btn btn--md btn--secondary">{t("Back to bills")}</Link>}
        />
      </div>
    );
  }

  const ok = payment.status === "Success";

  const handleReceipt = async () => {
    setDownloading(true);
    try {
      await downloadReceiptPdf(payment, user.name);
    } catch {
      showToast("Could not create the receipt. Please try again.", "error");
    } finally {
      setDownloading(false);
    }
  };

  return (
    <div className="page">
      <PageHeader title={ok ? "Payment successful" : "Payment failed"} subtitle={t("Bill for {month}", { month: payment.billLabel })} />

      <section className="card" role="status">
        {ok ? <CircleCheck size={40} aria-hidden="true" /> : <CircleX size={40} aria-hidden="true" />}
        <p>
          <StatusBadge status={payment.status} />
        </p>

        {ok ? (
          <>
            <p>
              {t("Transaction ID")} <strong className="mono">{payment.transactionId}</strong>
              <br />
              {formatAmount(payment.amount)} · {t(payment.method)} · {formatDateTime(payment.createdAt)}
            </p>
            <div className="row">
              <Button icon={<Download size={16} />} onClick={handleReceipt} disabled={downloading}>
                {downloading ? t("Preparing…") : t("Download receipt")}
              </Button>
              <Link to="/user/bills" className="btn btn--md btn--primary">
                {t("Back to bills")}
              </Link>
            </div>
          </>
        ) : (
          <>
            <p className="field__error" role="alert">
              {t(payment.message ?? "The payment did not go through. No money was taken.")}
            </p>
            <div className="row">
              <Link to={`/user/bills/${payment.billId}`} className="btn btn--md btn--ghost">
                {t("Back to bill")}
              </Link>
              <Link to={`/user/bills/${payment.billId}/pay`} className="btn btn--md btn--primary">
                {t("Retry")}
              </Link>
            </div>
          </>
        )}
      </section>
    </div>
  );
}