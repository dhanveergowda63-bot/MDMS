import { useState } from "react";
import type { ChangeEvent } from "react";
import { Download } from "lucide-react";
import Modal from "../../../shared/components/feedback/Modal";
import Button from "../../../shared/components/ui/Button";
import { useToast } from "../../../shared/components/feedback/toast-context";
import { useApi } from "../../../shared/hooks/useApi";
import { downloadTextFile, toCsv } from "../../../shared/utils/download";
import { errorMessage } from "../../../shared/utils/format";
import { createCustomer, getAllZoneCustomers } from "../services/customerService";
import { createMeter, getAllZoneMeters } from "../services/meterService";
import {
  IMPORT_COLUMNS,
  IMPORT_EXAMPLE,
  checkCustomerImport,
  checkMeterImport,
} from "../utils/csvImport";
import type { ImportKind, ImportRow, ParsedImport } from "../utils/csvImport";
import { useTranslation } from "../../../shared/i18n/useTranslation";
import "./csvImport.css";

interface CsvImportModalProps {
  kind: ImportKind;
  zoneId: string;
  zoneName: string;
  onClose: () => void;
  onImported: () => void; // reload the table behind the dialog
}

type AnyRow = ImportRow<Record<string, string>>;

// Server result per file line: undefined = not sent yet, null = saved, string = error.
type Results = Record<number, string | null>;

const LABEL: Record<ImportKind, string> = { meters: "meters", customers: "customers" };

// Upload a CSV, preview every row with its errors, then import the valid rows after confirmation.
export default function CsvImportModal({ kind, zoneId, zoneName, onClose, onImported }: CsvImportModalProps) {
  const { showToast } = useToast();
  const { t } = useTranslation();
  const what = t(LABEL[kind]);
  const [fileName, setFileName] = useState("");
  const [parsed, setParsed] = useState<ParsedImport<Record<string, string>> | null>(null);
  const [results, setResults] = useState<Results>({});
  const [importing, setImporting] = useState(false);
  const [done, setDone] = useState(false);

  // What the file is checked against: existing meters and customers of this zone.
  const known = useApi(
    async (signal) => {
      const [meters, customers] = await Promise.all([
        kind === "meters" ? getAllZoneMeters(zoneId, { sort: { field: "id", direction: "asc" }, search: "", status: "" }, signal) : [],
        getAllZoneCustomers(zoneId, signal),
      ]);
      return {
        meterNumbers: new Set(meters.map((m) => m.id)),
        customersByEmail: new Map(customers.map((c) => [c.email.toLowerCase(), c])),
        emails: new Set(customers.map((c) => c.email.toLowerCase())),
      };
    },
    `import-known:${kind}:${zoneId}`,
  );

  const onFile = async (e: ChangeEvent<HTMLInputElement>) => {
    const file = e.target.files?.[0];
    e.target.value = ""; // the same file can be chosen again after fixing it
    if (!file || !known.data) return;
    if (file.size > 1_000_000) {
      showToast("The file is larger than 1 MB.", "error");
      return;
    }
    const text = await file.text();
    setFileName(file.name);
    setResults({});
    setDone(false);
    setParsed(kind === "meters" ? checkMeterImport(text, known.data) : checkCustomerImport(text, known.data));
  };

  const downloadTemplate = () =>
    downloadTextFile(toCsv(IMPORT_COLUMNS[kind], [IMPORT_EXAMPLE[kind]]), `MDMS-${kind}-template.csv`, "text/csv;charset=utf-8");

  const valid = parsed?.rows.filter((r) => r.errors.length === 0) ?? [];
  const invalid = (parsed?.rows.length ?? 0) - valid.length;

  // One request per row, in file order, so every row gets its own result.
  const runImport = async () => {
    setImporting(true);
    let saved = 0;
    for (const row of valid) {
      const v = row.values;
      try {
        if (kind === "meters")
          await createMeter({
            meterNumber: v.meterNumber,
            ownerId: Number(v.ownerId),
            address: v.address,
            tariffCategory: v.tariffCategory,
            installedOn: v.installedDate,
          });
        else await createCustomer({ name: v.name, email: v.email, phone: v.phone });
        saved++;
        setResults((r) => ({ ...r, [row.line]: null }));
      } catch (error) {
        setResults((r) => ({ ...r, [row.line]: errorMessage(error) }));
      }
    }
    setImporting(false);
    setDone(true);
    if (saved > 0) onImported();
    const failed = valid.length - saved;
    showToast(
      failed === 0
        ? t("Imported {count} {what}.", { count: saved, what })
        : t("Imported {count} {what}, {failed} failed. See the table.", { count: saved, what, failed }),
      failed === 0 ? "success" : "error",
    );
  };

  const columns = IMPORT_COLUMNS[kind];
  const statusCell = (row: AnyRow) => {
    const server = results[row.line];
    if (row.errors.length > 0)
      return (
        <ul className="csv-import__errors">
          {row.errors.map((e) => (
            <li key={e}>{t(e)}</li>
          ))}
        </ul>
      );
    if (server === null) return <span className="csv-import__ok">{t("Imported")}</span>;
    if (typeof server === "string")
      return (
        <ul className="csv-import__errors">
          <li>{t(server)}</li>
        </ul>
      );
    return <span className="csv-import__ok">{t("Ready")}</span>;
  };

  return (
    <Modal
      open
      size="lg"
      onClose={importing ? () => {} : onClose}
      title={t("Import {what} (CSV)", { what })}
      footer={
        <>
          <Button onClick={onClose} disabled={importing}>
            {done ? "Close" : "Cancel"}
          </Button>
          {!done && (
            <Button variant="primary" onClick={runImport} disabled={importing || valid.length === 0 || !!parsed?.fileErrors.length}>
              {importing ? "Importing…" : t("Import {count} {what}", { count: valid.length, what })}
            </Button>
          )}
        </>
      }
    >
      <p className="csv-import__intro">
        {t("Add {what} to zone {zone} from a CSV file. Columns: {columns}.", {
          what,
          zone: zoneName,
          columns: columns.join(", "),
        })}
        {kind === "customers" && ` ${t("Each new customer gets an email with their login details.")}`}
      </p>

      <div className="csv-import__file">
        <input type="file" accept=".csv,text/csv" onChange={onFile} disabled={!known.data || importing} />
        <Button variant="ghost" size="sm" icon={<Download size={14} />} onClick={downloadTemplate}>
          Download template
        </Button>
      </div>
      {known.error ? <div className="csv-import__file-errors">{errorMessage(known.error)}</div> : null}

      {parsed && (
        <>
          {parsed.fileErrors.length > 0 ? (
            <div className="csv-import__file-errors">{parsed.fileErrors.map((e) => t(e)).join(" ")}</div>
          ) : (
            <p className="csv-import__summary">
              {fileName}: {t("{count} rows", { count: parsed.rows.length })},{" "}
              <strong>{t("{count} ready", { count: valid.length })}</strong>
              {invalid > 0 && `, ${t("{count} with errors (they are skipped)", { count: invalid })}`}.
            </p>
          )}

          {parsed.rows.length > 0 && (
            <div className="csv-import__table">
              <table>
                <thead>
                  <tr>
                    <th>{t("Line")}</th>
                    {columns.map((c) => (
                      <th key={c}>{c}</th>
                    ))}
                    <th>{t("Status")}</th>
                  </tr>
                </thead>
                <tbody>
                  {parsed.rows.map((row) => (
                    <tr
                      key={row.line}
                      className={row.errors.length > 0 || typeof results[row.line] === "string" ? "has-error" : ""}
                    >
                      <td>{row.line}</td>
                      {columns.map((c) => (
                        <td key={c}>{row.values[c]}</td>
                      ))}
                      <td>{statusCell(row)}</td>
                    </tr>
                  ))}
                </tbody>
              </table>
            </div>
          )}
        </>
      )}
    </Modal>
  );
}
