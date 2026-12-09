import { translate } from "../i18n/i18n";
import { formatKwh, formatNumber } from "./format";

// The measured value or threshold of an automatic alert, with the unit of its rule.
export function formatAlertValue(type: string, value: number | null): string {
  if (value === null) return "—";
  switch (type) {
    case "High consumption":
    case "Low consumption":
      return formatKwh(value, 2);
    case "Abnormal reading":
      return translate("{count} events", { count: formatNumber(value, 0) });
    case "Inactive meter":
      return translate("{count} h", { count: formatNumber(value, 0) });
    default:
      return formatNumber(value, 2);
  }
}
