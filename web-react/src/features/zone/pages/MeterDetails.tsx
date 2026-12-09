import { useState } from "react";
import { Link, useNavigate, useParams } from "react-router-dom";
import { ArrowLeft, ChartColumn, SearchX } from "lucide-react";
import PageHeader from "../../../shared/components/ui/PageHeader";
import Button from "../../../shared/components/ui/Button";
import StatusBadge from "../../../shared/components/data/StatusBadge";
import DataTable from "../../../shared/components/data/DataTable";
import type { Column } from "../../../shared/components/data/DataTable";
import Input from "../../../shared/components/forms/Input";
import LiveMeterChart from "../../../shared/components/meters/LiveMeterChart";
import { refreshLiveMeter } from "../../../shared/components/meters/liveMeter";
import type { LiveMeterSnapshot } from "../../../shared/components/meters/liveMeter";
import { usePollingApi } from "../../../shared/hooks/usePollingApi";
import { useCurrentUser } from "../../../shared/auth/auth-context";
import { istDate } from "../../../services/api";
import type { TimeRange } from "../../../shared/components/charts/TimeRangeToggle";
import EmptyState from "../../../shared/components/feedback/EmptyState";
import Loader from "../../../shared/components/feedback/Loader";
import { useApi } from "../../../shared/hooks/useApi";
import type { SortState } from "../../../shared/types/api";
import type { Meter, MeterReading } from "../../../shared/types/models";
import { errorMessage, formatDate, formatDateTime, formatKwh, isNotFound } from "../../../shared/utils/format";
import { getMeter, getMeterReadingHistory } from "../services/meterService";
import { useTranslation } from "../../../shared/i18n/useTranslation";

const READINGS_PAGE_SIZE = 10;

const readingColumns: Column<MeterReading>[] = [
  { key: "date", header: "Date", sortable: true, render: (r) => formatDate(r.date) },
  { key: "readingKwh", header: "Reading", align: "right", render: (r) => <span className="mono">{formatKwh(r.readingKwh, 3)}</span> },
  {
    key: "consumptionKwh",
    header: "Consumption",
    sortable: true,
    align: "right",
    render: (r) => <span className="mono">{formatKwh(r.consumptionKwh, 3)}</span>,
  },
];

function MeterInfo({ meter, live }: { meter: Meter; live?: LiveMeterSnapshot }) {
  const { t } = useTranslation();
  return (
    <section className="card">
      <h2 className="card__title">{t("Meter information")}</h2>
      <dl className="detail-grid">
        <div>
          <dt>{t("Meter ID")}</dt>
          <dd>{meter.id}</dd>
        </div>
        <div>
          <dt>{t("Owner")}</dt>
          <dd>
            {meter.ownerName} <span className="muted">({meter.ownerId})</span>
          </dd>
        </div>
        <div>
          <dt>{t("Status")}</dt>
          <dd>
            <StatusBadge status={meter.status} />
          </dd>
        </div>
        <div>
          <dt>{t("Tariff category")}</dt>
          <dd>{t(meter.tariffCategory)}</dd>
        </div>
        <div>
          <dt>{t("Installed on")}</dt>
          <dd>{formatDate(meter.installedDate)}</dd>
        </div>
        <div>
          <dt>{t("Last register reading")}</dt>
          <dd className="mono">
            {formatKwh(live ? live.latest?.registerKwh : meter.lastReadingKwh, 3)}
            <div className="muted">{formatDateTime(live ? live.latest?.readAt : meter.lastReadingAt, true)}</div>
          </dd>
        </div>
        <div style={{ gridColumn: "1 / -1" }}>
          <dt>{t("Address")}</dt>
          <dd>{meter.address}</dd>
        </div>
      </dl>
    </section>
  );
}

function MeterUsage({ meter }: { meter: Meter }) {
  const [range, setRange] = useState<TimeRange>("week");
  const [page, setPage] = useState(1);
  const [sort, setSort] = useState<SortState>({ field: "date", direction: "desc" });
  const [date, setDate] = useState("");
  const { t } = useTranslation();

  const live = usePollingApi(
    (signal, previous: LiveMeterSnapshot | undefined) => refreshLiveMeter(meter, { range, date: date || undefined, analysis: null }, signal, previous),
    `live-meter:${meter.id}:${range}:${date}`,
  );
  const archive = useApi((signal) => getMeterReadingHistory(meter, signal), `meter-history:${meter.id}`);
  const daily = new Map((archive.data ?? []).map((row) => [row.date, row]));
  for (const [day, row] of live.data?.daily ?? []) daily.set(day, row);
  const sortKey = sort.field === "consumptionKwh" ? "consumptionKwh" : "date";
  const direction = sort.direction === "desc" ? -1 : 1;
  const rows = [...daily.values()].sort((a, b) => (a[sortKey] < b[sortKey] ? -direction : a[sortKey] > b[sortKey] ? direction : 0));
  const pageStart = (page - 1) * READINGS_PAGE_SIZE;

  return (
    <>
      <MeterInfo meter={meter} live={live.data} />
      <LiveMeterChart
        live={live}
        range={range}
        onRangeChange={setRange}
        actions={
          <Input label="Chart date" type="date" value={date} min={meter.installedDate} max={istDate(new Date().toISOString())}
            onChange={(event) => setDate(event.target.value)} />
        }
      />

      <section className="page">
        <h2 className="card__title" style={{ margin: 0 }}>
          {t("Recent readings")}
        </h2>
        <DataTable
          columns={readingColumns}
          rows={rows.slice(pageStart, pageStart + READINGS_PAGE_SIZE)}
          rowKey={(r) => r.id}
          loading={archive.loading}
          error={archive.error ? errorMessage(archive.error) : undefined}
          emptyTitle="No readings"
          emptyMessage="Readings appear once the meter is active and reporting."
          sort={sort}
          onSortChange={(next) => {
            setSort(next);
            setPage(1);
          }}
          pagination={{
            page,
            pageSize: READINGS_PAGE_SIZE,
            total: rows.length,
            onPageChange: setPage,
          }}
        />
      </section>
    </>
  );
}

export default function MeterDetails() {
  const { meterId = "" } = useParams();
  const { role, zoneId } = useCurrentUser();
  const isEnterprise = role === "enterprise";
  const metersPath = isEnterprise ? "/enterprise/meters" : "/zone/meters";
  const navigate = useNavigate();
  const { t } = useTranslation();
  const meter = useApi((s) => getMeter(meterId, s), `meter:${meterId}`);

  const back = (
    <Button icon={<ArrowLeft size={16} />} onClick={() => navigate(metersPath)}>
      Back to meters
    </Button>
  );

  if (meter.loading) return <Loader label="Loading meter…" />;

  // A zone admin only sees meters of their own zone.
  const notInZone = !isEnterprise && meter.data?.zoneId !== zoneId;
  if (isNotFound(meter.error) || notInZone || meter.data?.id !== meterId) {
    return (
      <div className="page">
        <PageHeader title={t("Meter {id}", { id: meterId })} actions={back} />
        <div className="card">
          <EmptyState
            tone={meter.error && !isNotFound(meter.error) ? "error" : "default"}
            icon={<SearchX size={28} />}
            title={meter.error && !isNotFound(meter.error) ? "Could not load meter" : isEnterprise ? "Meter not found" : "Meter not found in your zone"}
            message={
              meter.error && !isNotFound(meter.error) ? (
                errorMessage(meter.error)
              ) : (
                <>
                  {t(isEnterprise ? "Meter {id} was not found." : "There is no meter {id} in this zone.", { id: meterId })}{" "}
                  <Link to={metersPath} className="link">{t("Back to meter list")}</Link>
                </>
              )
            }
          />
        </div>
      </div>
    );
  }

  const m = meter.data;
  return (
    <div className="page">
      <PageHeader
        title={
          <span className="row">
            {t("Meter {id}", { id: m.id })} <StatusBadge status={m.status} />
          </span>
        }
        subtitle={`${m.ownerName} · ${m.zoneName}`}
        actions={
          <>
            {back}
            {!isEnterprise && <Button
              icon={<ChartColumn size={16} />}
              onClick={() => navigate(`/zone/reports?meterId=${encodeURIComponent(m.id)}`)}
              disabled={m.status !== "Active"}
            >
              Usage report
            </Button>}
          </>
        }
      />
      <MeterUsage key={m.id} meter={m} />
    </div>
  );
}
