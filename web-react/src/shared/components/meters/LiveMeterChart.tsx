import ChartCard from "../charts/ChartCard";
import ConsumptionChart from "../charts/ConsumptionChart";
import type { TimeRange } from "../charts/TimeRangeToggle";
import { useTranslation } from "../../i18n/useTranslation";
import type { ApiResult } from "../../hooks/useApi";
import { errorMessage, formatDate, formatDateTime } from "../../utils/format";
import { meterChart } from "./liveMeter";
import type { LiveMeterSnapshot } from "./liveMeter";

interface Props {
  live: ApiResult<LiveMeterSnapshot>;
  range: TimeRange;
  onRangeChange: (range: TimeRange) => void;
  actions?: React.ReactNode;
}

export default function LiveMeterChart({ live, range, onRangeChange, actions }: Props) {
  const { t } = useTranslation();
  const chart = live.data && meterChart(live.data, range);
  return (
    <ChartCard
      title="Consumption"
      subtitle={live.data && (
        <>
          {formatDate(live.data.anchor)} · {t("Last synced {time}", { time: formatDateTime(live.data.syncedAt, true) })}
          {Boolean(live.error) && <span role="status"> · {t("Could not refresh readings.")}</span>}
        </>
      )}
      range={range}
      onRangeChange={onRangeChange}
      actions={actions}
      loading={live.loading}
      error={live.error && !live.data ? errorMessage(live.error) : undefined}
      empty={!chart?.hasReadings}
      emptyMessage="There are no readings in this range."
    >
      {chart && <ConsumptionChart data={chart.points} xKey="label" series={[{ key: "kwh", name: "Consumption" }]} type="bar" animate={false} />}
    </ChartCard>
  );
}
