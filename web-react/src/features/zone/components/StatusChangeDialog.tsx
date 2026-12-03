import { useState } from "react";
import ConfirmDialog from "../../../shared/components/feedback/ConfirmDialog";
import { useToast } from "../../../shared/components/feedback/toast-context";
import { errorMessage } from "../../../shared/utils/format";
import { NOT_SAVED_NOTE } from "../constants";
import { setMeterStatus } from "../services/meterService";

export interface StatusChangeTarget {
  kind: "meter" | "customer";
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
// Meters are saved (POST /meters/status); customers wait for their endpoint.
export default function StatusChangeDialog({ target, onClose, onDone }: StatusChangeDialogProps) {
  const { showToast } = useToast();
  const [busy, setBusy] = useState(false);
  if (!target) return null;

  const verb = target.activate ? "Activate" : "Deactivate";
  const single = target.ids.length === 1;
  const noun = single ? target.kind : `${target.ids.length} ${target.kind}s`;
  const consequence =
    target.kind === "meter"
      ? target.activate
        ? "They will start reporting readings again."
        : "They will stop reporting readings and won't raise alerts."
      : target.activate
        ? "The customer will be able to sign in again."
        : "The customer won't be able to sign in. Their meters stay in the zone.";

  const confirm = async () => {
    if (target.kind === "customer") {
      showToast(`${verb} ${target.ids[0]} confirmed. ${NOT_SAVED_NOTE}`, "info");
      onClose();
      return;
    }
    setBusy(true);
    try {
      const updated = await setMeterStatus(target.ids, target.activate ? "Active" : "Deactivated");
      showToast(`${verb}d ${updated} meter${updated === 1 ? "" : "s"}.`, "success");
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
      title={`${verb} ${noun}`}
      message={
        single ? (
          <>
            {verb} {target.kind} <strong>{target.ids[0]}</strong>
            {target.name ? ` (${target.name})` : ""}? {consequence}
          </>
        ) : (
          <>
            {verb} <strong>{noun}</strong>: {target.ids.join(", ")}? {consequence}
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
