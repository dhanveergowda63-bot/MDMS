import Select from "../../../shared/components/forms/Select";
import { useApi } from "../../../shared/hooks/useApi";
import { getAlertMeterOptions } from "../services/alertService";
import type { AlertListParams } from "../services/alertService";

type Filters = Pick<AlertListParams, "severity" | "status" | "type" | "meterId">;

interface Props {
  zoneId: string;
  filters: Filters;
  setFilters: (filters: Partial<Filters>) => void;
}

const options = (values: string[]) => values.map((value) => ({ value, label: value }));
const severityOptions = options(["Critical", "Warning", "Info"]);
const statusOptions = options(["Unresolved", "Open", "Acknowledged", "Resolved"]);
const typeOptions = options(["High consumption", "Low consumption", "Abnormal reading", "Inactive meter", "Tamper detected"]);

export default function AlertFilters({ zoneId, filters, setFilters }: Props) {
  const meters = useApi((signal) => getAlertMeterOptions(zoneId, signal), `alert-meter-options:${zoneId}`);
  return (
    <>
      <Select compact label="Severity" placeholder="All severities" options={severityOptions} value={filters.severity}
        onChange={(e) => setFilters({ severity: e.target.value as Filters["severity"] })} />
      <Select compact label="Status" placeholder="All statuses" options={statusOptions} value={filters.status}
        onChange={(e) => setFilters({ status: e.target.value as Filters["status"] })} />
      <Select compact label="Alert type" placeholder="All types" options={typeOptions} value={filters.type}
        onChange={(e) => setFilters({ type: e.target.value })} />
      <Select compact label="Meter" placeholder="All meters" options={meters.loading ? [] : meters.data ?? []}
        value={filters.meterId} onChange={(e) => setFilters({ meterId: e.target.value })} />
    </>
  );
}
