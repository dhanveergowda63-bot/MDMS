import { useState } from "react";
import type { ChangeEvent, FormEvent } from "react";
import PasswordField from "../../../shared/components/forms/PasswordField";
import {
  ResetLinkError,
  WeakPasswordError,
  resetPassword,
} from "../services/passwordResetService";
import { passwordRules, validateReset } from "../utils/validation";
import type {
  ResetLinkProblem,
  ResetPasswordErrors,
  ResetPasswordValues,
} from "../types/auth";
import { useTranslation } from "../../../shared/i18n/useTranslation";
import "./auth.css";

interface ResetPasswordFormProps {
  token: string;
  onDone: () => void;
  onLinkProblem: (problem: ResetLinkProblem) => void;
}

export default function ResetPasswordForm({
  token,
  onDone,
  onLinkProblem,
}: ResetPasswordFormProps) {
  const [values, setValues] = useState<ResetPasswordValues>({
    password: "",
    confirm: "",
  });
  const [errors, setErrors] = useState<ResetPasswordErrors>({});
  const [saving, setSaving] = useState(false);
  const [failed, setFailed] = useState(false);
  const { t } = useTranslation();

  const handleChange = (e: ChangeEvent<HTMLInputElement>) => {
    const { name, value } = e.target;
    setValues((prev) => ({ ...prev, [name]: value }));
    setErrors((prev) => ({ ...prev, [name]: undefined }));
  };

  const handleSubmit = async (e: FormEvent<HTMLFormElement>) => {
    e.preventDefault();
    const found = validateReset(values);
    setErrors(found);
    if (Object.keys(found).length > 0) return;

    setSaving(true);
    setFailed(false);
    try {
      await resetPassword(token, values.password);
      onDone();
    } catch (err) {
      setSaving(false);
      // The link expired or was used while the form was open.
      if (err instanceof ResetLinkError) onLinkProblem(err.problem);
      // The API has rules the browser can't check (common passwords, email name).
      else if (err instanceof WeakPasswordError) setErrors({ password: err.message });
      else setFailed(true);
    }
  };

  return (
    <form onSubmit={handleSubmit} noValidate>
      <PasswordField
        label="New password"
        name="password"
        autoComplete="new-password"
        value={values.password}
        onChange={handleChange}
        error={errors.password}
      />

      <ul className="auth-rules">
        {passwordRules.map((rule) => (
          <li
            key={rule.id}
            className={rule.test(values.password) ? "auth-rules__ok" : ""}
          >
            {t(rule.label)}
          </li>
        ))}
      </ul>

      <PasswordField
        label="Confirm password"
        name="confirm"
        autoComplete="new-password"
        value={values.confirm}
        onChange={handleChange}
        error={errors.confirm}
      />

      <button type="submit" className="auth-btn" disabled={saving}>
        {saving ? t("Saving…") : t("Reset password")}
      </button>
      {failed && (
        <p className="auth-error" role="alert">
          {t("We couldn't save your new password. Please try again.")}
        </p>
      )}
    </form>
  );
}