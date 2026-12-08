import { useState } from "react";
import type { FormEvent } from "react";
import { Link, useNavigate, useParams } from "react-router-dom";
import { ArrowLeft, CircleAlert, Wallet } from "lucide-react";
import EmptyState from "../../../shared/components/feedback/EmptyState";
import Loader from "../../../shared/components/feedback/Loader";
import { useToast } from "../../../shared/components/feedback/toast-context";
import Button from "../../../shared/components/ui/Button";
import PageHeader from "../../../shared/components/ui/PageHeader";
import { useApi } from "../../../shared/hooks/useApi";
import { isConflict } from "../../../services/api";
import { errorMessage, formatAmount, formatDate, formatKwh, isNotFound } from "../../../shared/utils/format";
import { getBill } from "../services/billService";
import { PAYMENT_METHODS, TEST_OUTCOMES, payBill } from "../services/paymentService";
import type { TestOutcome } from "../services/paymentService";
import "../components/endUser.css";
import type { PaymentMethod } from "../types/endUser";
import { formatMonth } from "../../../shared/utils/format";
import { useTranslation } from "../../../shared/i18n/useTranslation";

// Dev builds show two buttons, so the demo can show an approved and a declined payment without restarting the API.
const DEMO_OUTCOMES = import.meta.env.DEV;

export default function PayBillPage() {
  const { billId = "" } = useParams();
  const navigate = useNavigate();
  const { showToast } = useToast();
  const { t } = useTranslation();
  const bill = useApi((signal) => getBill(billId, signal), `bill:${billId}`);

  const [method, setMethod] = useState<PaymentMethod>("UPI");
  // New every time this page opens (Retry opens it again). Pressing Pay twice
  // sends the same key, so the API returns the first result instead of paying twice.
  const [idempotencyKey] = useState(() => crypto.randomUUID());
  const [paying, setPaying] = useState(false);
  const [error, setError] = useState<string | null>(null);

  const backLink = (
    <Link to={`/user/bills/${billId}`} className="btn btn--md btn--ghost back-link">
      <ArrowLeft size={16} /> {t("Back to bill")}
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
          message={errorMessage(bill.error)}
        />
      </div>
    );
  }

  const b = bill.data;

  if (b?.status === "Paid") {
    return (
      <div className="page">
        {backLink}
        <EmptyState icon={<Wallet size={28} />} title="This bill is already paid" message={t("Paid on {date}.", { date: formatDate(b.paidOn) })} />
      </div>
    );
  }

  const pay = async (testOutcome?: TestOutcome) => {
    if (paying) return;
    setPaying(true);
    setError(null);
    try {
      const payment = await payBill(billId, method, idempotencyKey, testOutcome);
      navigate(`/user/payments/${payment.id}`, { replace: true });
    } catch (err) {
      if (isConflict(err)) {
        showToast("This bill is already paid.", "info");
        navigate(`/user/bills/${billId}`, { replace: true });
        return;
      }
      setError(errorMessage(err));
      setPaying(false);
    }
  };

  // Enter or the main button: in a demo build the bank approves.
  const handlePay = (event: FormEvent) => {
    event.preventDefault();
    void pay(DEMO_OUTCOMES ? TEST_OUTCOMES.approve : undefined);
  };

  const lateFee = b ? b.amountDue - b.amount : 0;

  return (
    <div className="page">
      {backLink}
      <PageHeader
        title={b ? t("Pay bill for {month}", { month: formatMonth(b.month) }) : "Pay bill"}
        subtitle={b && t("Bill {id} · amount due {amount}", { id: b.id, amount: formatAmount(b.amountDue) })}
      />

      <div className="grid grid--2">
        <form className="card" onSubmit={handlePay} aria-busy={paying}>
          <h2 className="card__title">{t("Payment method")}</h2>
          <fieldset className="field" disabled={paying}>
            <legend className="field__label">{t("Pay with")}</legend>
            {PAYMENT_METHODS.map((m) => (
              <label key={m.value} className="checkbox">
                <input
                  type="radio"
                  name="method"
                  value={m.value}
                  checked={method === m.value}
                  onChange={() => setMethod(m.value)}
                />
                {t(m.label)}
              </label>
            ))}
          </fieldset>
          <p className="muted">{t("Demo payment: no real card, UPI or bank details are asked for or stored.")}</p>
          {DEMO_OUTCOMES && <p className="muted">{t("Demo build: choose how the mock bank answers.")}</p>}

          {error && (
            <p className="field__error" role="alert">
              {t(error)}
            </p>
          )}

          <div className="row">
            <Button variant="primary" type="submit" icon={<Wallet size={16} />} disabled={!b || paying}>
              {paying
                ? t("Processing…")
                : DEMO_OUTCOMES
                  ? t("Pay {amount} · bank approves", { amount: formatAmount(b?.amountDue) })
                  : t("Pay {amount}", { amount: formatAmount(b?.amountDue) })}
            </Button>
            {DEMO_OUTCOMES && (
              <Button type="button" icon={<CircleAlert size={16} />} onClick={() => void pay(TEST_OUTCOMES.decline)} disabled={!b || paying}>
                {t("Bank declines")}
              </Button>
            )}
            <Link to={`/user/bills/${billId}`} className="btn btn--md btn--ghost">
              {t("Cancel")}
            </Link>
          </div>
          {paying && <Loader label="Processing payment. Please do not close this page." />}
        </form>

        <section className="card">
          <h2 className="card__title">{t("Summary")}</h2>
          {b ? (
            <dl className="detail-grid">
              <div>
                <dt>{t("Bill month")}</dt>
                <dd>{formatMonth(b.month)}</dd>
              </div>
              <div>
                <dt>{t("Units used")}</dt>
                <dd>{formatKwh(b.unitsKwh, 2)}</dd>
              </div>
              <div>
                <dt>{t("Bill amount")}</dt>
                <dd>{formatAmount(b.amount)}</dd>
              </div>
              {lateFee > 0 && (
                <div>
                  <dt>{t("Late fee (after {date})", { date: formatDate(b.dueDate) })}</dt>
                  <dd>{formatAmount(lateFee)}</dd>
                </div>
              )}
              <div>
                <dt>{t("Total to pay")}</dt>
                <dd>{formatAmount(b.amountDue)}</dd>
              </div>
            </dl>
          ) : (
            <Loader />
          )}
        </section>
      </div>
    </div>
  );
}