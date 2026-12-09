import "./forms.css";
import { useTranslation } from "../../i18n/useTranslation";

interface ToggleProps {
  label: string;
  description?: string;
  checked: boolean;
  onChange: (checked: boolean) => void;
  disabled?: boolean;
}

export default function Toggle({ label, description, checked, onChange, disabled }: ToggleProps) {
  const { t } = useTranslation();
  return (
    <label className="toggle">
      <span className="toggle__text">
        <span className="toggle__label">{t(label)}</span>
        {description && <span className="field__hint">{t(description)}</span>}
      </span>
      <input
        type="checkbox"
        role="switch"
        className="toggle__input"
        checked={checked}
        disabled={disabled}
        onChange={(e) => onChange(e.target.checked)}
      />
      <span className="toggle__track" aria-hidden="true" />
    </label>
  );
}
