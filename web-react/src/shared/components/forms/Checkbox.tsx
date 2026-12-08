import type { InputHTMLAttributes } from "react";
import "./forms.css";
import { useTranslation } from "../../i18n/useTranslation";

interface CheckboxProps extends Omit<
  InputHTMLAttributes<HTMLInputElement>,
  "type"
> {
  label: string;
}

export default function Checkbox({ label, ...rest }: CheckboxProps) {
  const { t } = useTranslation();
  return (
    <label className="checkbox">
      <input type="checkbox" {...rest} />
      {t(label)}
    </label>
  );
}
