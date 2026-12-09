import {
  Bar,
  BarChart,
  CartesianGrid,
  Legend,
  Line,
  LineChart,
  ResponsiveContainer,
  Tooltip,
  XAxis,
  YAxis,
} from "recharts";
import { axisProps, chartColors, tooltipProps } from "./chartTheme";
import { formatNumber } from "../../utils/format";
import { useTranslation } from "../../i18n/useTranslation";

export interface ChartSeries<T> {
  key: keyof T & string;
  name: string;
  color?: string;
}

interface ConsumptionChartProps<T> {
  data: T[];
  xKey: keyof T & string;
  series: ChartSeries<T>[];
  type?: "line" | "bar";
  unit?: string;
  animate?: boolean;
}

const defaultColors = [chartColors.primary, chartColors.secondary];

// Line or bar chart of one or more numeric series; fills its parent's height.
export default function ConsumptionChart<T>({
  data,
  xKey,
  series,
  type = "line",
  unit = "kWh",
  animate,
}: ConsumptionChartProps<T>) {
  const { t } = useTranslation();
  // Plain strings: Recharts would otherwise infer a generic row type from the
  // key and reject it. The keys are already checked as keyof T in the props.
  const xDataKey: string = xKey;
  const seriesKey = (s: ChartSeries<T>): string => s.key;
  const color = (i: number) => series[i].color ?? defaultColors[i % defaultColors.length];
  const common = (
    <>
      <CartesianGrid vertical={false} stroke={chartColors.grid} strokeDasharray="3 3" />
      <XAxis dataKey={xDataKey} {...axisProps} minTickGap={12} />
      {/* Small values (e.g. hourly kWh) keep decimals so ticks don't all read "0". */}
      <YAxis
        {...axisProps}
        width={64}
        tickFormatter={(v: number) => formatNumber(v, Math.abs(v) < 0.1 ? 5 : Math.abs(v) < 10 ? 2 : 0)}
      />
      <Tooltip
        {...tooltipProps}
        formatter={(value, name) => [`${formatNumber(Number(value), Math.abs(Number(value)) < 10 ? 3 : 1)} ${t(unit)}`, name]}
      />
      {series.length > 1 && (
        <Legend wrapperStyle={{ fontSize: 12 }} formatter={(label) => <span className="muted">{label}</span>} />
      )}
    </>
  );

  return (
    <div className="consumption-chart">
      <span className="consumption-chart__unit">{t(unit)}</span>
      <ResponsiveContainer width="100%" height="100%">
        {type === "bar" ? (
          <BarChart data={data} margin={{ top: 8, right: 8, left: 0, bottom: 0 }}>
            {common}
            {series.map((s, i) => (
              <Bar
                key={s.key}
                dataKey={seriesKey(s)}
                name={t(s.name)}
                fill={color(i)}
                radius={[4, 4, 0, 0]}
                maxBarSize={48}
                isAnimationActive={animate}
              />
            ))}
          </BarChart>
        ) : (
          <LineChart data={data} margin={{ top: 8, right: 8, left: 0, bottom: 0 }}>
            {common}
            {series.map((s, i) => (
              <Line
                key={s.key}
                type="monotone"
                dataKey={seriesKey(s)}
                name={t(s.name)}
                stroke={color(i)}
                strokeWidth={2}
                strokeDasharray={i % 2 > 0 ? "5 4" : undefined}
                dot={data.length <= 31 ? { r: 2.5, fill: "var(--surface)", strokeWidth: 1.5 } : false}
                activeDot={{ r: 4 }}
                isAnimationActive={animate}
              />
            ))}
          </LineChart>
        )}
      </ResponsiveContainer>
    </div>
  );
}
