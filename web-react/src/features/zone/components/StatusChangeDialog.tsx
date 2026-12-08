import { useState } from "react";
import ConfirmDialog from "../../../shared/components/feedback/ConfirmDialog";
import { useToast } from "../../../shared/components/feedback/toast-context";
import { errorMessage } from "../../../shared/utils/format";
import { setCustomerStatus } from "../services/customerService";
import { setMeterStatus } from "../services/meterService";
import { useTranslation } from "../../../shared/i18n/useTranslation";

export interface StatusChangeTarget {
  kind: "meter" | "customer" | "user"; // "user": customers and zone admins (enterprise)
  ids: string[]; // one row action, or the checked rows
  name?: string; // owner or customer name, shown for a single row
  activate: boolean;
}

interface StatusChangeDialogProps {
  target: StatusChangeTarget | null;
  onClose: () => void;
  onDone?: () => void; // reload the list
}

// Confirmation for Activate / Deactivate, for one row or the checked rows.
// Saved with POST /meters/status or POST /users/status.
export default function StatusChangeDialog({ target, onClose, onDone }: StatusChangeDialogProps) {
  const { showToast } = useToast();
  const [busy, setBusy] = useState(false);
  const { t } = useTranslation();
  if (!target) return null;

  const verb = target.activate ? "Activate" : "Deactivate";
  const single = target.ids.length === 1;
  // Whole phrases are the translation keys, e.g. "Deactivate meter", "Activate {count} customers".
  const title = single
    ? t(`${verb} ${target.kind}`)
    : t(`${verb} {count} ${target.kind}s`, { count: target.ids.length });
  const plural = t(`{count} ${target.kind}s`, { count: target.ids.length });
  const consequence =
    target.kind === "meter"
      ? target.activate
        ? "They will start reporting readings again."
        : "They will stop reporting readings and won't raise alerts."
      : target.activate
        ? "They will be able to sign in again."
        : target.kind === "customer"
          ? "They won't be able to sign in. Their meters stay in the zone."
          : "They won't be able to sign in.";

  const confirm = async () => {
    setBusy(true);
    try {
      const status = target.activate ? "Active" : "Deactivated";
      const updated =
        target.kind === "meter" ? await setMeterStatus(target.ids, status) : await setCustomerStatus(target.ids, status);
      showToast(t(`${verb}d {count} ${target.kind}(s).`, { count: updated }), "success");
      onDone?.();
      onClose();
    } catch (error) {
      showToast(errorMessage(error), "error");
    } finally {
      setBusy(false);
    }
  };

  return (
    <ConfirmDialog
      open
      title={title}
      message={
        single ? (
          <>
            {title} <strong>{target.ids[0]}</strong>
            {target.name ? ` (${target.name})` : ""}? {t(consequence)}
          </>
        ) : (
          <>
            {t(verb)} <strong>{plural}</strong>: {target.ids.join(", ")}? {t(consequence)}
          </>
        )
      }
      confirmLabel={verb}
      danger={!target.activate}
      busy={busy}
      onCancel={onClose}
      onConfirm={() => void confirm()}
    />
  );
}
