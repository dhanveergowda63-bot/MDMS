import { useState } from "react";
import { useSearchParams } from "react-router-dom";
import type { ReactNode } from "react";
import LiveMeterChart from "../../../shared/components/meters/LiveMeterChart";
import { analysisDates, refreshLiveMeter } from "../../../shared/components/meters/liveMeter";
import type { DateRange, LiveMeterSnapshot } from "../../../shared/components/meters/liveMeter";
import { usePollingApi } from "../../../shared/hooks/usePollingApi";
import { istDate } from "../../../services/api";
import { CalendarRange, CircleAlert, Gauge, TrendingDown, TrendingUp, Zap } from "lucide-react";
import ChartCard from "../../../shared/components/charts/ChartCard";
import ConsumptionChart from "../../../shared/components/charts/ConsumptionChart";
import type { TimeRange } from "../../../shared/components/charts/TimeRangeToggle";
import DataTable from "../../../shared/components/data/DataTable";
import type { Column } from "../../../shared/components/data/DataTable";
import Loader from "../../../shared/components/feedback/Loader";
import EmptyState from "../../../shared/components/feedback/EmptyState";
import Button from "../../../shared/components/ui/Button";
import Select from "../../../shared/components/forms/Select";
import Input from "../../../shared/components/forms/Input";
import PageHeader from "../../../shared/components/ui/PageHeader";
import StatCard from "../../../shared/components/ui/StatCard";
import { useApi } from "../../../shared/hooks/useApi";
import { useCurrentUser } from "../../../shared/auth/auth-context";
import {
  errorMessage,
  formatDate,
  formatDateTime,
  formatKwh,
  formatPercent,
  formatShortDate,
} from "../../../shared/utils/format";
import { getMeterDataContext, selectCustomerMeter } from "../services/meterDataService";
import { getCustomerMeters } from "../services/meterService";
import type { Meter } from "../../../shared/types/models";
import { daysInRange } from "../utils/dates";
import { compareBuckets, groupReadings } from "../utils/readings";
import type { Granularity, ReadingBucket } from "../utils/readings";
import { translate as t } from "../../../shared/i18n/i18n";
import { useTranslation } from "../../../shared/i18n/useTranslation";
import "../components/endUser.css";

// This page is the detailed analysis: any date range, grouping, comparison with the
// previous period and every reading. The dashboard only shows a quick overview.

const PAGE_SIZE = 10;
const granularities: TimeRange[] = ["day", "week", "month"];

const columns: Column<ReadingBucket>[] = [
  { key: "label", header: "Date", render: (b) => <strong>{b.label}</strong> },
  { key: "readingKwh", header: "Reading", align: "right", render: (b) => formatKwh(b.readingKwh, 3) },
  { key: "consumptionKwh", header: "Difference", align: "right", render: (b) => formatKwh(b.consumptionKwh, 3) },
  { key: "notes", header: "Notes", render: (b) => b.notes || <span className="muted">—</span> },
];

// Returns an error message per field, or an empty object when the range is valid.
function validateRange(range: DateRange, firstDate: string, lastDate: string) {
  const errors: Partial<Record<keyof DateRange, string>> = {};
  if (!range.from) errors.from = "Choose a start date.";
  else if (firstDate && range.from < firstDate) errors.from = t("Readings start on {date}.", { date: formatDate(firstDate) });
  if (!range.to) errors.to = "Choose an end date.";
  else if (lastDate && range.to > lastDate) errors.to = t("The latest reading is from {date}.", { date: formatDate(lastDate) });
  if (range.from && range.to && range.from > range.to) errors.to = "The end date must be after the start date.";
  return errors;
}

export default function MeterDataPage() {
  const customerId = useCurrentUser().id;
  const [params, setParams] = useSearchParams();
  const meters = useApi((signal) => getCustomerMeters(customerId, signal), `customer-meters:${customerId}`);
  const owned = (meters.data ?? []).filter((meter) => meter.ownerId === customerId);
  const meter = selectCustomerMeter(owned, params.get("meter"));
  if (meters.loading) return <Loader label="Loading meter…" />;
  if (!meter) {
    return (
      <div className="page">
        <PageHeader title="Meter data" />
        <EmptyState
          tone={meters.error ? "error" : "default"}
          title={meters.error ? "Could not load meter data" : "No meter assigned"}
          message={meters.error ? errorMessage(meters.error) : undefined}
        />
      </div>
    );
  }
  const selector = owned.length > 1 && (
    <Select label="Meter" value={meter.id} options={owned.map(({ id }) => ({ value: id, label: id }))}
      onChange={(event) => {
        const selected = event.target.value;
        setParams((current) => {
          const next = new URLSearchParams(current);
          next.set("meter", selected);
          return next;
        });
      }} />
  );
  return <MeterData key={meter.id} meter={meter} selector={selector} />;
}

function MeterData({ meter, selector }: { meter: Meter; selector: ReactNode }) {
  const [chartRange, setChartRange] = useState<TimeRange>("month");
  const [granularity, setGranularity] = useState<Granularity>("day");
  const [chosenRange, setChosenRange] = useState<DateRange | null>(null);
  const [page, setPage] = useState(1);
  useTranslation(); // re-render on a language change

  const context = useApi((signal) => getMeterDataContext(meter, signal), `meter-data:${meter.id}`);
  const firstDate = context.data?.firstDate ?? meter.installedDate;
  const validSelection = chosenRange && chosenRange.from && chosenRange.to && chosenRange.from <= chosenRange.to
    && (!firstDate || chosenRange.from >= firstDate) ? chosenRange : null;
  const live = usePollingApi(
    (signal, previous: LiveMeterSnapshot | undefined) => refreshLiveMeter(meter, {
      range: chartRange, date: validSelection?.to, analysis: validSelection,
    }, signal, previous),
    JSON.stringify([meter.id, chartRange, validSelection]),
  );
  const latest = live.data?.latest;
  const lastDate = live.data ? (latest ? istDate(latest.readAt) : "") : context.data?.lastDate ?? "";
  const defaultRange = lastDate ? analysisDates(null, lastDate) : { from: "", to: "" };
  const range: DateRange = chosenRange ?? { from: defaultRange.from && firstDate > defaultRange.from ? firstDate : defaultRange.from, to: defaultRange.to };
  const errors = chosenRange && (!live.loading || !validSelection)
    ? validateRange(range, firstDate, lastDate) : {};
  const rangeValid = !!lastDate && (!chosenRange || !!validSelection) && !errors.from && !errors.to;

  const setRangeField = (field: keyof DateRange, value: string) => {
    setChosenRange({ ...range, [field]: value });
    setPage(1);
  };

  if (context.error) {
    return (
      <div className="page">
        <PageHeader title="Meter data" actions={selector} />
        <EmptyState
          tone="error"
          icon={<CircleAlert size={28} />}
          title="Could not load meter data"
          message={errorMessage(context.error)}
        />
      </div>
    );
  }

  // Group and compare in the browser: the server already returned only this range.
  const dates = rangeValid ? analysisDates(range, lastDate) : undefined;
  const rows = live.data ? [...live.data.daily.values()] : [];
  const data = dates && live.data ? {
    current: rows.filter((r) => r.date >= range.from && r.date <= range.to),
    previous: rows.filter((r) => r.date >= dates.previousFrom && r.date <= dates.previousTo),
    previousFrom: dates.previousFrom,
    previousTo: dates.previousTo,
  } : undefined;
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

  const loading = context.loading || live.loading;
  const tableRows = [...current].reverse(); // newest first
  const pageRows = tableRows.slice((page - 1) * PAGE_SIZE, page * PAGE_SIZE);

  return (
    <div className="page">
      <PageHeader
        title="Meter data"
        subtitle={
          firstDate && lastDate
            ? t("Detailed readings of smart meter {id} · data from {from} to {to}", {
                id: meter.id,
                from: formatDate(firstDate),
                to: formatDate(lastDate),
              })
            : "Detailed readings and usage analysis"
        }
      />

      <section className="card">
        <div className="row meter-data__filters">
          {selector}
          <Input
            label="From"
            type="date"
            value={range.from}
            min={firstDate}
            max={lastDate}
            onChange={(e) => setRangeField("from", e.target.value)}
            error={errors.from}
            disabled={!lastDate}
          />
          <Input
            label="To"
            type="date"
            value={range.to}
            min={firstDate}
            max={lastDate}
            onChange={(e) => setRangeField("to", e.target.value)}
            error={errors.to}
            disabled={!lastDate}
          />
          {chosenRange && <Button size="sm" onClick={() => { setChosenRange(null); setPage(1); }}>Latest readings</Button>}
          <div>
            <strong>{t("Last register reading")}</strong>
            <div>{formatKwh(live.data ? latest?.registerKwh : meter.lastReadingKwh, 3)}</div>
            <div className="muted">{formatDateTime(live.data ? latest?.readAt : meter.lastReadingAt, true)}</div>
          </div>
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

      <LiveMeterChart live={live} range={chartRange} onRangeChange={setChartRange} />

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
        error={live.error && !live.data ? errorMessage(live.error) : undefined}
        empty={!loading && chartPoints.length === 0}
        emptyMessage={rangeValid ? "There are no readings in this range." : "Choose a valid date range to see the chart."}
      >
        <ConsumptionChart
          data={chartPoints}
          xKey="label"
          animate={false}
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
        error={live.error && !live.data ? errorMessage(live.error) : undefined}
        emptyTitle="No readings"
        emptyMessage={rangeValid ? "There are no readings in this range." : "Fix the date range to see readings."}
        pagination={{ page, pageSize: PAGE_SIZE, total: tableRows.length, onPageChange: setPage }}
      />
    </div>
  );
}
