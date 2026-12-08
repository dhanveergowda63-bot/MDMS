import { useState } from "react";
import { Bell, CircleAlert, CreditCard, History, LineChart, Receipt, Wallet, Zap } from "lucide-react";
import ChartCard from "../../../shared/components/charts/ChartCard";
import ConsumptionChart from "../../../shared/components/charts/ConsumptionChart";
import type { TimeRange } from "../../../shared/components/charts/TimeRangeToggle";
import EmptyState from "../../../shared/components/feedback/EmptyState";
import StatCard from "../../../shared/components/ui/StatCard";
import { useApi } from "../../../shared/hooks/useApi";
import { useCurrentUser } from "../../../shared/auth/auth-context";
import {
  errorMessage,
  formatCurrency,
  formatDate,
  formatKwh,
  formatShortDate,
} from "../../../shared/utils/format";
import QuickActions from "../components/QuickActions";
import WelcomeBanner from "../components/WelcomeBanner";
import { getConsumptionSeries, getDashboardSummary } from "../services/dashboardService";
import { monthStart } from "../utils/dates";
import { useTranslation } from "../../../shared/i18n/useTranslation";

export default function Dashboard() {
  // No real login in Phase 1: the end-user area always shows the demo customer.
  const customerId = useCurrentUser().id; // the logged-in customer
  const [range, setRange] = useState<TimeRange>("week");
  const { t, language } = useTranslation();

  const summary = useApi((signal) => getDashboardSummary(customerId, signal), customerId);
  const s = summary.data;

  // The chart waits for the summary (it needs the meter and the newest date),
  // then reloads whenever the range changes.
  const chart = useApi(
    (signal) =>
      s
        ? getConsumptionSeries(range, customerId, s.meter.id, s.latestReadingDate, signal)
        : Promise.reject(new Error("Summary not loaded")),
    // The language is in the key so the chart labels are rebuilt in the new language.
    s ? `${range}|${s.meter.id}|${s.latestReadingDate}|${language}` : null,
  );

  if (summary.error) {
    return (
      <EmptyState
        tone="error"
        icon={<CircleAlert size={28} />}
        title="Could not load your dashboard"
        message={errorMessage(summary.error)}
      />
    );
  }

  const loading = summary.loading;
  // What the customer must pay now: bill amounts plus any late fee.
  const outstanding = s?.unpaidBills.reduce((sum, b) => sum + b.amountDue, 0) ?? 0;
  const overdueCount = s?.unpaidBills.filter((b) => b.status === "Overdue").length ?? 0;
  // "Pay bill" opens the oldest unpaid bill, or the bills list when all are paid.
  const billToPay = s?.unpaidBills[0];

  return (
    <div className="page">
      <WelcomeBanner
        loading={loading}
        name={s?.customer.name}
        zoneName={s?.meter.zoneName}
        meterId={s?.meter.id}
        lastSyncedAt={s?.meter.lastReadingAt}
      />

      <div className="grid grid--stats">
        <StatCard
          label="Current consumption"
          tone="energy"
          icon={<Zap size={18} />}
          loading={loading}
          value={formatKwh(s?.monthToDateKwh)}
          hint={
            s &&
            t("This month, {from} to {to}", {
              from: formatShortDate(monthStart(s.latestReadingDate)),
              to: formatShortDate(s.latestReadingDate),
            })
          }
          link={{ to: "/user/meter-data", label: "Meter data" }}
        />
        <StatCard
          label="This month's bill"
          tone="analytics"
          icon={<Receipt size={18} />}
          loading={loading}
          value={formatCurrency(s?.currentBill?.amount)}
          hint={
            s?.currentBill &&
            t("{month} · due {date}", { month: s.currentBill.label, date: formatDate(s.currentBill.dueDate) })
          }
          link={
            s?.currentBill
              ? { to: `/user/bills/${s.currentBill.id}`, label: "Bill details" }
              : undefined
          }
        />
        <StatCard
          label="Outstanding balance"
          icon={<Wallet size={18} />}
          tone={overdueCount > 0 ? "danger" : "default"}
          loading={loading}
          value={formatCurrency(outstanding)}
          hint={
            s &&
            (s.unpaidBills.length === 0
              ? "All bills are paid"
              : t("{unpaid} unpaid, {overdue} overdue", { unpaid: s.unpaidBills.length, overdue: overdueCount }))
          }
          link={{ to: "/user/bills", label: "Payment" }}
        />
        <StatCard
          label="Last payment"
          tone={s?.lastPayment ? "success" : "default"}
          icon={<CreditCard size={18} />}
          loading={loading}
          value={formatCurrency(s?.lastPayment?.amount)}
          hint={
            s?.lastPayment ? t("Paid on {date}", { date: formatDate(s.lastPayment.date) }) : s && "No payments yet"
          }
          link={{ to: "/user/payments", label: "Payment history" }}
        />
      </div>

      <ChartCard
        title="Electricity consumption overview"
        subtitle={chart.data?.description}
        range={range}
        onRangeChange={setRange}
        loading={loading || chart.loading}
        error={chart.error ? errorMessage(chart.error) : undefined}
        empty={chart.data?.points.length === 0}
      >
        <ConsumptionChart
          data={chart.data?.points ?? []}
          xKey="label"
          series={[{ key: "kwh", name: "Consumption" }]}
          type={range === "month" || range === "year" ? "bar" : "line"}
        />
      </ChartCard>

      <QuickActions
        actions={[
          {
            label: "Pay bill",
            to: billToPay ? `/user/bills/${billToPay.id}` : "/user/bills",
            icon: <Wallet size={16} />,
            primary: true,
          },
          { label: "View bill history", to: "/user/bills", icon: <History size={16} /> },
          { label: "View detailed usage", to: "/user/meter-data", icon: <LineChart size={16} /> },
          { label: "Manage notifications", to: "/profile?tab=notifications", icon: <Bell size={16} /> },
        ]}
      />
    </div>
  );
}
