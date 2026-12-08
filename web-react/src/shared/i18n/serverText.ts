import { formatDate, formatMonth } from "../utils/format";
import { getLanguage, translate } from "./i18n";

// Notification titles and messages are saved by the server (and the seed data) as English
// sentences. They always follow one of the templates below, so the browser recognises the
// sentence, takes out the changing parts (amount, month, date, meter...) and builds it again
// in the chosen language. A sentence that matches no template is shown as it is.
// When the server gets a new notification text, add its template here and the key to hi.ts / kn.ts.

const MONTHS = ["jan", "feb", "mar", "apr", "may", "jun", "jul", "aug", "sep", "oct", "nov", "dec"];
const MONTH = "([A-Z][a-z]+ \\d{4})"; // "Oct 2026" or "October 2026"
const DAY = "(\\d{1,2} [A-Z][a-z]+ \\d{4})"; // "01 Dec 2026" or "1 Dec 2026"
const AMOUNT = "((?:₹|Rs )[\\d,.]+)"; // "₹1,319" or "Rs 1234.00"

// "Oct 2026" -> "अक्टू॰ 2026"
function month(text: string): string {
  const [name, year] = text.split(" ");
  const index = MONTHS.indexOf(name.slice(0, 3).toLowerCase());
  return index < 0 ? text : formatMonth(`${year}-${String(index + 1).padStart(2, "0")}`);
}

// "01 Dec 2026" -> "1 दिस॰ 2026"
function day(text: string): string {
  const [d, name, year] = text.split(" ");
  const index = MONTHS.indexOf(name.slice(0, 3).toLowerCase());
  if (index < 0) return text;
  return formatDate(`${year}-${String(index + 1).padStart(2, "0")}-${d.padStart(2, "0")}`);
}

const keep = (text: string) => text;

interface Template {
  pattern: RegExp;
  key: string; // the English template in the dictionaries
  parts: [name: string, convert: (text: string) => string][];
}

const template = (pattern: string, key: string, ...parts: Template["parts"]): Template => ({
  pattern: new RegExp(`^${pattern}$`),
  key,
  parts,
});

const TEMPLATES: Template[] = [
  // Seed data (scripts/generate-db.mjs)
  template(`${MONTH} bill is ready`, "{month} bill is ready", ["month", month]),
  template(
    `Your bill of ${AMOUNT} for ([\\d.,]+) kWh is due on ${DAY}\\.`,
    "Your bill of {amount} for {kwh} kWh is due on {date}.",
    ["amount", keep], ["kwh", keep], ["date", day],
  ),
  template(
    `We received ${AMOUNT} for your ${MONTH} bill\\. Thank you\\.`,
    "We received {amount} for your {month} bill. Thank you.",
    ["amount", keep], ["month", month],
  ),
  template(
    `Your ${MONTH} bill of ${AMOUNT} is due on ${DAY}\\.`,
    "Your {month} bill of {amount} is due on {date}.",
    ["month", month], ["amount", keep], ["date", day],
  ),
  template(
    `Your ${MONTH} bill of ${AMOUNT} was due on ${DAY}\\.`,
    "Your {month} bill of {amount} was due on {date}.",
    ["month", month], ["amount", keep], ["date", day],
  ),
  template(
    `You used ([\\d.,]+) kWh on ${DAY}, more than usual\\.`,
    "You used {kwh} kWh on {date}, more than usual.",
    ["kwh", keep], ["date", day],
  ),
  template(
    "Power may be off from (\\d{1,2}:\\d{2}) to (\\d{1,2}:\\d{2}) in (.+) for line maintenance\\.",
    "Power may be off from {from} to {to} in {zone} for line maintenance.",
    ["from", keep], ["to", keep], ["zone", keep],
  ),
  template(
    "(Critical|Warning|Info) alert: (.+)",
    "{severity} alert: {type}",
    ["severity", translate], ["type", translate],
  ),
  template("(.+) on (M-\\d+) in (.+)", "{type} on {meter} in {zone}", ["type", translate], ["meter", keep], ["zone", keep]),

  // .NET backend (BillGenerator.cs, PaymentCommands.cs)
  template(`Bill for ${MONTH}`, "Bill for {month}", ["month", month]),
  template(`${AMOUNT} is due on ${DAY}\\.`, "{amount} is due on {date}.", ["amount", keep], ["date", day]),
  template(`Payment received for ${MONTH}`, "Payment received for {month}", ["month", month]),
  template(`Payment failed for ${MONTH}`, "Payment failed for {month}", ["month", month]),
  template(
    `We received ${AMOUNT} for your ${MONTH} bill\\. Transaction ID (\\S+)\\.`,
    "We received {amount} for your {month} bill. Transaction ID {id}.",
    ["amount", keep], ["month", month], ["id", keep],
  ),
  template(
    `Your payment of ${AMOUNT} for ${MONTH} did not go through\\. No money was taken\\. Please try again\\.`,
    "Your payment of {amount} for {month} did not go through. No money was taken. Please try again.",
    ["amount", keep], ["month", month],
  ),
];

// Translates one server sentence. Fixed titles ("Payment overdue") are plain dictionary keys.
export function translateServerText(text: string): string {
  if (getLanguage() === "en" || !text) return text;
  for (const { pattern, key, parts } of TEMPLATES) {
    const match = pattern.exec(text);
    if (!match) continue;
    const vars: Record<string, string> = {};
    parts.forEach(([name, convert], i) => {
      vars[name] = convert(match[i + 1]);
    });
    return translate(key, vars);
  }
  return translate(text);
}
