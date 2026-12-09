import { Bar, BarChart, ResponsiveContainer, Tooltip, XAxis, YAxis } from "recharts";
import { chartColors, tooltipProps } from "../../../shared/components/charts/chartTheme";
import { formatKwh } from "../../../shared/utils/format";
import { useTranslation } from "../../../shared/i18n/useTranslation";
import type { DashboardZoneConsumption } from "../services/zoneMapService";
import "./zoneConsumptionChart.css";

interface Props {
  data: DashboardZoneConsumption[];
  unavailable: ReadonlyMap<string, unknown>;
}

export default function ZoneConsumptionChart({ data, unavailable }: Props) {
  const { t } = useTranslation();
  const valueLabel = (kwh: number | null, failed: boolean, detailed = false) => {
    if (kwh === null) return t(failed ? "Unavailable" : "No readings");
    if (kwh > 0 && kwh < 0.1) return detailed ? formatKwh(kwh, 5) : t("<0.1 kWh");
    return formatKwh(kwh);
  };
  const labels = new Map(data.map((row) => [row.zoneId, row.zone]));
  const maxKwh = data.reduce((max, row) => Math.max(max, row.kwh ?? 0), 0);

  return (
    <div className="zone-consumption-chart">
      <div className="zone-consumption-chart__grid">
        {/* Equal grid rows match Recharts' category bands and let full names wrap as HTML. */}
        <dl className="zone-consumption-chart__labels">
          {data.map((row, index) => (
            <div key={row.zoneId} className="zone-consumption-chart__row">
              <dt style={{ gridRow: index + 1 }}>{row.zone}</dt>
              <dd className={row.kwh === null ? "muted" : undefined} style={{ gridRow: index + 1 }}>
                {valueLabel(row.kwh, unavailable.has(row.zoneId))}
              </dd>
            </div>
          ))}
        </dl>
        <div className="zone-consumption-chart__plot" style={{ gridRow: `1 / span ${data.length}` }}>
          <ResponsiveContainer width="100%" height="100%" style={{ position: "absolute", inset: 0 }}>
            <BarChart data={data} layout="vertical" margin={{ top: 0, right: 0, bottom: 0, left: 0 }}>
              <XAxis type="number" domain={[0, maxKwh || 1]} hide />
              <YAxis type="category" dataKey="zoneId" allowDuplicatedCategory={false} hide />
              <Tooltip
                {...tooltipProps}
                filterNull={false}
                position={{ x: 0 }}
                wrapperStyle={{ maxWidth: "min(220px, 48cqw)" }}
                contentStyle={{ ...tooltipProps.contentStyle, whiteSpace: "normal", overflowWrap: "anywhere" }}
                labelFormatter={(label) => labels.get(String(label))}
                formatter={(value, name, item) => [
                  valueLabel(typeof value === "number" ? value : null, unavailable.has(item.payload.zoneId), true),
                  name,
                ]}
              />
              <Bar
                dataKey="kwh"
                name={t("Average per day")}
                fill={chartColors.primary}
                radius={[0, 3, 3, 0]}
                maxBarSize={12}
                minPointSize={(value) => typeof value === "number" && value > 0 ? 2 : 0}
                isAnimationActive={false}
              />
            </BarChart>
          </ResponsiveContainer>
        </div>
      </div>
    </div>
  );
}
