import { useMemo, useState } from "react";
import { BellRing, CircleCheck, Clock, Receipt } from "lucide-react";
import PageHeader from "../../../shared/components/ui/PageHeader";
import StatCard from "../../../shared/components/ui/StatCard";
import Button from "../../../shared/components/ui/Button";
import Select from "../../../shared/components/forms/Select";
import ConfirmDialog from "../../../shared/components/feedback/ConfirmDialog";
import { useToast } from "../../../shared/components/feedback/toast-context";
import { useApi } from "../../../shared/hooks/useApi";
import { errorMessage, formatCurrency, formatMonth, formatNumber } from "../../../shared/utils/format";
import { generateBills, getBillMonthSummary, processDueBills } from "../services/billingService";

// The last `count` finished months in India time, newest first: { value: "2026-11", label: "November 2026" }.
function finishedMonths(count: number) {
  const parts = new Intl.DateTimeFormat("en-CA", {
    timeZone: "Asia/Kolkata",
    year: "numeric",
    month: "2-digit",
  }).formatToParts(new Date());
  let year = Number(parts.find((p) => p.type === "year")?.value);
  let month = Number(parts.find((p) => p.type === "month")?.value);

  const months = [];
  for (let i = 0; i < count; i++) {
    month -= 1;
    if (month === 0) {
      month = 12;
      year -= 1;
    }
    const value = `${year}-${String(month).padStart(2, "0")}`;
    months.push({ value, label: formatMonth(`${value}-01`) });
  }
  return months;
}

type Action = "generate" | "due";

export default function BillingPage() {
  const months = useMemo(() => finishedMonths(12), []);
  const [selected, setSelected] = useState(months[0].value);
  const [year, month] = selected.split("-").map(Number);
  const monthLabel = months.find((m) => m.value === selected)?.label ?? selected;

  // Bumped after an action so the summary reloads.
  const [version, setVersion] = useState(0);
  const summary = useApi(
    (signal) => getBillMonthSummary(year, month, signal),
    `bill-summary:${selected}:${version}`,
  );

  const [confirming, setConfirming] = useState<Action | null>(null);
  const [busy, setBusy] = useState(false);
  const { showToast } = useToast();

  async function run() {
    if (!confirming) return;
    setBusy(true);
    try {
      if (confirming === "generate") {
        const r = await generateBills(year, month);
        showToast(`${monthLabel}: ${r.created} bills created, ${r.skipped} already billed`, "success");
      } else {
        const r = await processDueBills();
        showToast(`${r.overdue} bills marked overdue, ${r.reminded} due-date reminders sent`, "success");
      }
      setVersion((v) => v + 1);
    } catch (error) {
      showToast(errorMessage(error), "error");
    } finally {
      setBusy(false);
      setConfirming(null);
    }
  }

  const s = summary.data;
  const failed = summary.error !== undefined;
  const value = (n: number | undefined, money = false) =>
    failed || n === undefined ? "—" : money ? formatCurrency(n) : formatNumber(n, 0);

  return (
    <div className="page">
      <PageHeader
        title="Billing"
        subtitle="Generate monthly bills with the official tariff and follow what is paid"
        actions={
          <>
            <Select
              compact
              label="Billing month"
              options={months}
              value={selected}
              onChange={(e) => setSelected(e.target.value)}
            />
            <Button variant="secondary" icon={<BellRing size={16} />} onClick={() => setConfirming("due")}>
              Run due-date check
            </Button>
            <Button icon={<Receipt size={16} />} onClick={() => setConfirming("generate")}>
              Generate bills
            </Button>
          </>
        }
      />

      {failed && <p className="muted">Could not load the summary: {errorMessage(summary.error)}</p>}

      <div className="grid grid--stats">
        <StatCard
          label={`Bills for ${monthLabel}`}
          icon={<Receipt size={18} />}
          loading={summary.loading}
          value={value(s?.bills)}
          hint={
            s && !failed
              ? s.bills === 0
                ? "Not generated yet"
                : `${s.pending} pending · ${s.overdue} overdue · ${s.paid} paid`
              : undefined
          }
        />
        <StatCard
          label="Billed"
          icon={<Receipt size={18} />}
          tone="energy"
          loading={summary.loading}
          value={value(s?.billed, true)}
          hint="Bill amounts plus late fees"
        />
        <StatCard
          label="Collected"
          icon={<CircleCheck size={18} />}
          tone="success"
          loading={summary.loading}
          value={value(s?.collected, true)}
          hint="Paid bills"
        />
        <StatCard
          label="Outstanding"
          icon={<Clock size={18} />}
          tone={s && s.overdue > 0 ? "danger" : s && s.outstanding > 0 ? "warning" : "default"}
          loading={summary.loading}
          value={value(s?.outstanding, true)}
          hint="Pending and overdue bills"
        />
      </div>

      <ConfirmDialog
        open={confirming === "generate"}
        title={`Generate bills for ${monthLabel}?`}
        message={`Every customer with an active meter gets a bill for ${monthLabel} from their readings, due on the 12th of the next month, and is notified. Customers who already have a bill for this month are skipped.`}
        confirmLabel="Generate bills"
        busy={busy}
        onCancel={() => { if (!busy) setConfirming(null); }}
        onConfirm={run}
      />
      <ConfirmDialog
        open={confirming === "due"}
        title="Run the due-date check?"
        message="Unpaid bills past their due date become overdue with the late fee, and customers with a bill due in the next days get a reminder. Each bill is handled only once."
        confirmLabel="Run check"
        busy={busy}
        onCancel={() => { if (!busy) setConfirming(null); }}
        onConfirm={run}
      />
    </div>
  );
}
