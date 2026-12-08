import { forwardRef, useState } from "react";
import { Eye, EyeOff } from "lucide-react";
import Input from "./Input";
import type { InputProps } from "./Input";
import { useTranslation } from "../../i18n/useTranslation";

type PasswordFieldProps = Omit<InputProps, "type" | "endAdornment">;

const PasswordField = forwardRef<HTMLInputElement, PasswordFieldProps>(
  (props, ref) => {
    const [visible, setVisible] = useState(false);
    const { t } = useTranslation();
    return (
      <Input
        {...props}
        ref={ref}
        type={visible ? "text" : "password"}
        endAdornment={
          <button
            type="button"
            className="field__adornment"
            onClick={() => setVisible((v) => !v)}
            aria-label={visible ? t("Hide password") : t("Show password")}
          >
            {visible ? <EyeOff size={17} aria-hidden="true" /> : <Eye size={17} aria-hidden="true" />}
          </button>
        }
      />
    );
  },
);
PasswordField.displayName = "PasswordField";

export default PasswordField;
