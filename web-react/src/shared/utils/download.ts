// Helpers for files the browser downloads: CSV text and the "Save" step.

export type CsvCell = string | number | null | undefined;

// Excel runs a cell that starts with one of these as a formula ("CSV injection").
const FORMULA_START = /^[=+\-@\t\r]/;

function csvCell(value: CsvCell): string {
  if (value === null || value === undefined) return "";
  if (typeof value === "number") return String(value);
  // A leading apostrophe makes Excel show the text instead of running it.
  let text = FORMULA_START.test(value) ? `'${value}` : value;
  // Quote cells that contain a comma, a quote or a line break.
  if (/[",\r\n]/.test(text)) text = `"${text.replace(/"/g, '""')}"`;
  return text;
}

// A header row plus data rows, as CSV text (comma-separated, Windows line endings).
export function toCsv(header: string[], rows: CsvCell[][]): string {
  return [header, ...rows].map((row) => row.map(csvCell).join(",")).join("\r\n");
}

// Saves text as a file in the browser's Downloads.
export function downloadTextFile(content: string, fileName: string, type: string): void {
  // The BOM (byte order mark, U+FEFF) tells Excel the file is UTF-8,
  // so names with accents show correctly.
  const BOM = String.fromCharCode(0xfeff);
  const blob = new Blob([BOM, content], { type });
  const url = URL.createObjectURL(blob);
  const link = document.createElement("a");
  link.href = url;
  link.download = fileName;
  document.body.appendChild(link);
  link.click();
  link.remove();
  // Give the browser a moment to start the download before freeing the memory.
  setTimeout(() => URL.revokeObjectURL(url), 1000);
}
