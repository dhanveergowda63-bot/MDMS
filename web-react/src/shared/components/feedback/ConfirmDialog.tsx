import type { ReactNode } from "react";
import Modal from "./Modal";
import Button from "../ui/Button";
import { useTranslation } from "../../i18n/useTranslation";

interface ConfirmDialogProps {
  open: boolean;
  title: string;
  message: ReactNode;
  confirmLabel?: string;
  danger?: boolean;
  busy?: boolean; // disables the buttons while the action runs
  onConfirm: () => void;
  onCancel: () => void;
}

export default function ConfirmDialog({
  open,
  title,
  message,
  confirmLabel = "Confirm",
  danger,
  busy,
  onConfirm,
  onCancel,
}: ConfirmDialogProps) {
  const { t, tn } = useTranslation();
  return (
    <Modal
      open={open}
      onClose={onCancel}
      title={t(title)}
      size="sm"
      footer={
        <>
          <Button onClick={onCancel} disabled={busy}>{t("Cancel")}</Button>
          <Button variant={danger ? "danger" : "primary"} onClick={onConfirm} disabled={busy}>
            {t(confirmLabel)}
          </Button>
        </>
      }
    >
      <p className="confirm__message">{tn(message)}</p>
    </Modal>
  );
}
