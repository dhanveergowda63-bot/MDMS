import { useRef, useState } from "react";
import type { FormEvent } from "react";
import Modal from "../../../shared/components/feedback/Modal";
import Button from "../../../shared/components/ui/Button";
import StatusBadge from "../../../shared/components/data/StatusBadge";
import type { Alert } from "../../../shared/types/models";
import { errorMessage, formatDateTime } from "../../../shared/utils/format";
import { useTranslation } from "../../../shared/i18n/useTranslation";
import { canTransition, changeAlertStatus, validateAlertNote } from "../services/alertService";
import type { AlertTransition } from "../services/alertService";

export interface AlertDialogTarget {
  alert: Alert;
  transition?: AlertTransition;
}

interface Props {
  target: AlertDialogTarget;
  onClose: () => void;
  onSaved: () => void;
}

export default function AlertDialog({ target: { alert, transition }, onClose, onSaved }: Props) {
  const { t } = useTranslation();
  const [note, setNote] = useState("");
  const [busy, setBusy] = useState(false);
  const submitting = useRef(false);
  const [error, setError] = useState("");
  const resolving = transition === "resolve";
  const title = resolving ? "Resolve alert" : transition ? "Acknowledge alert" : "Alert details";

  async function submit(event: FormEvent<HTMLFormElement>) {
    event.preventDefault();
    if (!transition || submitting.current || !canTransition(alert.status, transition)) return;
    const validation = validateAlertNote(transition, note);
    if (validation) {
      setError(validation);
      return;
    }
    submitting.current = true;
    setBusy(true);
    setError("");
    try {
      await changeAlertStatus(alert.id, transition, note);
      onSaved();
    } catch (cause) {
      setError(errorMessage(cause));
    } finally {
      submitting.current = false;
      setBusy(false);
    }
  }

  return (
    <Modal open onClose={() => { if (!submitting.current) onClose(); }} title={title}>
      <form className="page" onSubmit={submit}>
        <strong>{t(alert.type)} · #{alert.id}</strong>
        <p>{alert.message}</p>
        <dl className="detail-grid">
          <div><dt>{t("Meter")}</dt><dd>{alert.meterId}</dd></div>
          <div><dt>{t("Severity")}</dt><dd><StatusBadge status={alert.severity} /></dd></div>
          <div><dt>{t("Status")}</dt><dd><StatusBadge status={alert.status} /></dd></div>
          <div><dt>{t("Raised")}</dt><dd>{formatDateTime(alert.createdAt)}</dd></div>
          {alert.statusChangedAt && <div><dt>{t("Status changed")}</dt><dd>{formatDateTime(alert.statusChangedAt)}</dd></div>}
          {alert.statusChangedBy != null && <div><dt>{t("Administrator")}</dt><dd>#{alert.statusChangedBy}</dd></div>}
          {alert.resolvedAt && <div><dt>{t("Resolved at")}</dt><dd>{formatDateTime(alert.resolvedAt)}</dd></div>}
          {alert.statusChangeNote && (
            <div><dt>{t(alert.status === "Resolved" ? "Resolution note" : "Acknowledgement note")}</dt><dd>{alert.statusChangeNote}</dd></div>
          )}
        </dl>
        {transition && (
          <>
            <label className="field">
              <span className="field__label">{t(resolving ? "Resolution note" : "Acknowledgement note (optional)")}</span>
              <textarea className="field__input" rows={3} required={resolving} value={note}
                onChange={(event) => setNote(event.target.value)} disabled={busy} />
            </label>
            {error && <p className="field__error" role="alert">{t(error)}</p>}
          </>
        )}
        <div className="row">
          <Button onClick={onClose} disabled={busy}>{transition ? "Cancel" : "Close"}</Button>
          {transition && <Button type="submit" variant="primary" disabled={busy}>{title}</Button>}
        </div>
      </form>
    </Modal>
  );
}
