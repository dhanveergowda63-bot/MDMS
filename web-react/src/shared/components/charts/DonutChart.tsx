import {
  Cell,
  Legend,
  Pie,
  PieChart,
  ResponsiveContainer,
  Tooltip,
} from "recharts";
import { tooltipProps } from "./chartTheme";
import { formatNumber } from "../../utils/format";
import { useTranslation } from "../../i18n/useTranslation";

export interface DonutSlice {
  name: string;
  value: number;
  color: string; // any CSS colour, e.g. "var(--success)"
}

interface DonutChartProps {
  data: DonutSlice[];
  centerValue?: string; // big text in the hole, e.g. the total
  centerLabel?: string; // small text under it
  unit?: string; // shown in the tooltip, e.g. "users"
}

// Donut chart that fills its parent's height and follows the light/dark theme.
export default function DonutChart({
  data,
  centerValue,
  centerLabel,
  unit = "",
}: DonutChartProps) {
  const { t } = useTranslation();
  const slices = data.map((slice) => ({ ...slice, name: t(slice.name) }));
  return (
    <div style={{ position: "relative", width: "100%", height: "100%" }}>
      <ResponsiveContainer width="100%" height="100%">
        <PieChart>
          <Pie
            data={slices}
            dataKey="value"
            nameKey="name"
            innerRadius="58%"
            outerRadius="82%"
            paddingAngle={data.length > 1 ? 2 : 0}
            stroke="none"
          >
            {slices.map((slice) => (
              <Cell key={slice.name} fill={slice.color} />
            ))}
          </Pie>
          <Tooltip
            {...tooltipProps}
            formatter={(value, name) => [
              `${formatNumber(Number(value), 0)} ${unit && t(unit)}`.trim(),
              name,
            ]}
          />
          <Legend wrapperStyle={{ fontSize: 12 }} formatter={(label) => <span className="muted">{label}</span>} />
        </PieChart>
      </ResponsiveContainer>
      {centerValue && (
        <div
          style={{
            position: "absolute",
            top: "50%",
            left: "50%",
            transform: "translate(-50%, -62%)",
            textAlign: "center",
            pointerEvents: "none",
          }}
        >
          <div className="mono" style={{ fontSize: 28, fontWeight: 600, color: "var(--text)" }}>
            {centerValue}
          </div>
          {centerLabel && (
            <div style={{ fontSize: 13, color: "var(--text-muted)" }}>
              {t(centerLabel)}
            </div>
          )}
        </div>
      )}
    </div>
  );
}
