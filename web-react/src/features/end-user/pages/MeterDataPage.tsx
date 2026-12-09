import { useState } from "react";
import { CalendarRange, CircleAlert, Gauge, TrendingDown, TrendingUp, Zap } from "lucide-react";
import ChartCard from "../../../shared/components/charts/ChartCard";
import ConsumptionChart from "../../../shared/components/charts/ConsumptionChart";
import type { TimeRange } from "../../../shared/components/charts/TimeRangeToggle";
import DataTable from "../../../shared/components/data/DataTable";
import type { Column } from "../../../shared/components/data/DataTable";
import EmptyState from "../../../shared/components/feedback/EmptyState";
import Input from "../../../shared/components/forms/Input";
import PageHeader from "../../../shared/components/ui/PageHeader";
import StatCard from "../../../shared/components/ui/StatCard";
import { useApi } from "../../../shared/hooks/useApi";
import { useCurrentUser } from "../../../shared/auth/auth-context";
import {
  errorMessage,
  formatDate,
  formatKwh,
  formatPercent,
  formatShortDate,
} from "../../../shared/utils/format";
import { getMeterDataContext, getPeriodReadings } from "../services/meterDataService";
import { addDays, daysInRange } from "../utils/dates";
import { compareBuckets, groupReadings } from "../utils/readings";
import type { Granularity, ReadingBucket } from "../utils/readings";
import { translate as t } from "../../../shared/i18n/i18n";
import { useTranslation } from "../../../shared/i18n/useTranslation";
import "../components/endUser.css";

// This page is the detailed analysis: any date range, grouping, comparison with the
// previous period and every reading. The dashboard only shows a quick overview.

const DEFAULT_DAYS = 30;
const PAGE_SIZE = 10;
const granularities: TimeRange[] = ["day", "week", "month"];

const columns: Column<ReadingBucket>[] = [
  { key: "label", header: "Date", render: (b) => <strong>{b.label}</strong> },
  { key: "readingKwh", header: "Reading", align: "right", render: (b) => formatKwh(b.readingKwh, 2) },
  { key: "consumptionKwh", header: "Difference", align: "right", render: (b) => formatKwh(b.consumptionKwh, 2) },
  { key: "notes", header: "Notes", render: (b) => b.notes || <span className="muted">—</span> },
];

interface DateRange {
  from: string;
  to: string;
}

// Returns an error message per field, or an empty object when the range is valid.
function validateRange(range: DateRange, firstDate: string, lastDate: string) {
  const errors: Partial<Record<keyof DateRange, string>> = {};
  if (!range.from) errors.from = "Choose a start date.";
  else if (range.from < firstDate) errors.from = t("Readings start on {date}.", { date: formatDate(firstDate) });
  if (!range.to) errors.to = "Choose an end date.";
  else if (range.to > lastDate) errors.to = t("The latest reading is from {date}.", { date: formatDate(lastDate) });
  if (range.from && range.to && range.from > range.to) errors.to = "The end date must be after the start date.";
  return errors;
}

export default function MeterDataPage() {
  const customerId = useCurrentUser().id; // the logged-in customer
  const [granularity, setGranularity] = useState<Granularity>("day");
  const [chosenRange, setChosenRange] = useState<DateRange | null>(null);
  const [page, setPage] = useState(1);
  useTranslation(); // re-render on a language change

  // 1. Which meter, and which dates have readings (limits for the date pickers).
  const context = useApi((signal) => getMeterDataContext(customerId, signal), `meter-data:${customerId}`);
  const ctx = context.data;
  const firstDate = ctx?.firstDate ?? "";
  const lastDate = ctx?.lastDate ?? "";

  // Until the user picks dates, show the last 30 days of data.
  const range: DateRange = chosenRange ?? {
    from: lastDate ? addDays(lastDate, -(DEFAULT_DAYS - 1)) : "",
    to: lastDate,
  };
  const errors = ctx && lastDate ? validateRange(range, firstDate, lastDate) : {};
  const rangeValid = !!lastDate && !errors.from && !errors.to;

  // 2. Readings for the range and the period before it. Skipped (key null) while the range is invalid.
  const readings = useApi(
    (signal) =>
      ctx ? getPeriodReadings(ctx.meter.id, range.from, range.to, signal) : Promise.reject(new Error("No meter")),
    ctx && rangeValid ? `readings:${ctx.meter.id}:${range.from}:${range.to}` : null,
  );

  const setRangeField = (field: keyof DateRange, value: string) => {
    setChosenRange({ ...range, [field]: value });
    setPage(1);
  };

  if (context.error || (ctx && !lastDate)) {
    return (
      <div className="page">
        <PageHeader title="Meter data" />
        <EmptyState
          tone={context.error ? "error" : "default"}
          icon={context.error ? <CircleAlert size={28} /> : <Gauge size={28} />}
          title={context.error ? "Could not load meter data" : "No readings yet"}
          message={context.error ? errorMessage(context.error) : "Your meter has not sent any readings."}
        />
      </div>
    );
  }

  // Group and compare in the browser: the server already returned only this range.
  const data = rangeValid ? readings.data : undefined;
  const current = data ? groupReadings(data.current, granularity, range.from) : [];
  const previous = data ? groupReadings(data.previous, granularity, data.previousFrom) : [];
  const chartPoints = compareBuckets(current, previous);

  const totalKwh = data?.current.reduce((sum, r) => sum + r.consumptionKwh, 0) ?? 0;
  const previousKwh = data?.previous.reduce((sum, r) => sum + r.consumptionKwh, 0) ?? 0;
  const days = data?.current.length ?? 0;
  // Only compare with the previous period when it has data for every day.
  const fullPrevious = data && data.previous.length === daysInRange(data.previousFrom, data.previousTo);
  const change = fullPrevious && previousKwh > 0 ? ((totalKwh - previousKwh) / previousKwh) * 100 : null;
  const peak = data?.current.reduce((max, r) => (r.consumptionKwh > max.consumptionKwh ? r : max), data.current[0]);

  const loading = context.loading || (rangeValid && readings.loading);
  const tableRows = [...current].reverse(); // newest first
  const pageRows = tableRows.slice((page - 1) * PAGE_SIZE, page * PAGE_SIZE);

  return (
    <div className="page">
      <PageHeader
        title="Meter data"
        subtitle={
          ctx
            ? t("Detailed readings of smart meter {id} · data from {from} to {to}", {
                id: ctx.meter.id,
                from: formatDate(firstDate),
                to: formatDate(lastDate),
              })
            : "Detailed readings and usage analysis"
        }
      />

      <section className="card">
        <div className="row meter-data__filters">
          <Input
            label="From"
            type="date"
            value={range.from}
            min={firstDate}
            max={lastDate}
            onChange={(e) => setRangeField("from", e.target.value)}
            error={errors.from}
            disabled={!ctx}
          />
          <Input
            label="To"
            type="date"
            value={range.to}
            min={firstDate}
            max={lastDate}
            onChange={(e) => setRangeField("to", e.target.value)}
            error={errors.to}
            disabled={!ctx}
          />
        </div>
      </section>

      <div className="grid grid--stats">
        <StatCard
          label="Total usage"
          icon={<Zap size={18} />}
          loading={loading}
          value={formatKwh(data ? totalKwh : null)}
          hint={data && t("{days} days of readings", { days })}
        />
        <StatCard
          label="Daily average"
          icon={<CalendarRange size={18} />}
          loading={loading}
          value={formatKwh(days ? totalKwh / days : null)}
        />
        <StatCard
          label="Change vs previous period"
          icon={change !== null && change < 0 ? <TrendingDown size={18} /> : <TrendingUp size={18} />}
          tone={change === null ? "default" : change > 10 ? "warning" : change < -10 ? "success" : "default"}
          loading={loading}
          value={change === null ? "—" : formatPercent(change)}
          hint={
            data &&
            (change === null
              ? "No full previous period to compare with"
              : t("{units} from {from} to {to}", {
                  units: formatKwh(previousKwh),
                  from: formatShortDate(data.previousFrom),
                  to: formatShortDate(data.previousTo),
                }))
          }
        />
        <StatCard
          label="Peak day"
          icon={<Gauge size={18} />}
          loading={loading}
          value={formatKwh(peak?.consumptionKwh)}
          hint={peak && formatDate(peak.date)}
        />
      </div>

      <ChartCard
        title="Current vs previous period"
        subtitle={
          data &&
          t("{from} – {to} compared with {prevFrom} – {prevTo}", {
            from: formatShortDate(range.from),
            to: formatShortDate(range.to),
            prevFrom: formatShortDate(data.previousFrom),
            prevTo: formatShortDate(data.previousTo),
          })
        }
        range={granularity}
        ranges={granularities}
        onRangeChange={(next) => {
          if (next !== "year") setGranularity(next);
          setPage(1);
        }}
        loading={loading}
        error={readings.error ? errorMessage(readings.error) : undefined}
        empty={!loading && chartPoints.length === 0}
        emptyMessage={rangeValid ? "There are no readings in this range." : "Fix the date range to see the chart."}
      >
        <ConsumptionChart
          data={chartPoints}
          xKey="label"
          series={[
            { key: "current", name: "Current period" },
            { key: "previous", name: "Previous period" },
          ]}
        />
      </ChartCard>

      <DataTable
        caption="Meter readings"
        columns={columns}
        rows={pageRows}
        rowKey={(b) => b.key}
        loading={loading}
        error={readings.error ? errorMessage(readings.error) : undefined}
        emptyTitle="No readings"
        emptyMessage={rangeValid ? "There are no readings in this range." : "Fix the date range to see readings."}
        pagination={{ page, pageSize: PAGE_SIZE, total: tableRows.length, onPageChange: setPage }}
      />
    </div>
  );
}
