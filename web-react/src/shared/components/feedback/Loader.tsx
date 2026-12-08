import { LoaderCircle } from "lucide-react";
import "./feedback.css";
import { useTranslation } from "../../i18n/useTranslation";

interface LoaderProps {
  label?: string;
  fullPage?: boolean;
}

export default function Loader({ label = "Loading…", fullPage }: LoaderProps) {
  const { t } = useTranslation();
  return (
    <div className={`loader ${fullPage ? "loader--page" : ""}`} role="status" aria-live="polite">
      <LoaderCircle className="loader__icon" size={fullPage ? 32 : 22} />
      <span>{t(label)}</span>
    </div>
  );
}
