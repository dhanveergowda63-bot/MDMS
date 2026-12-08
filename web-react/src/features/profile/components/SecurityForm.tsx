import { useState } from "react";
import { KeyRound } from "lucide-react";
import PasswordField from "../../../shared/components/forms/PasswordField";
import { useToast } from "../../../shared/components/feedback/toast-context";
import Button from "../../../shared/components/ui/Button";
import { useForm } from "../../../shared/hooks/useForm";
import { passwordRules } from "../../auth/utils/validation";
import type { SecurityFormValues } from "../types/profile";
import { errorMessage } from "../../../shared/utils/format";
import { changePassword } from "../services/profileService";
import { validateSecurity } from "../utils/validation";
import { useTranslation } from "../../../shared/i18n/useTranslation";

const empty: SecurityFormValues = { current: "", password: "", confirm: "" };

// Security tab: change password. The rule list ticks off as the user types.
export default function SecurityForm() {
  const { showToast } = useToast();
  const { t } = useTranslation();
  const { values, errors, setField, handleSubmit, reset } = useForm(empty, validateSecurity);

  const [saving, setSaving] = useState(false);

  const submit = handleSubmit(async (v) => {
    setSaving(true);
    try {
      await changePassword(v.current, v.password);
      reset(); // never keep passwords in the form after a change
      showToast("Password updated.", "success");
    } catch (error) {
      // Wrong current password or a rule only the server checks (e.g. a common password).
      showToast(errorMessage(error), "error");
    } finally {
      setSaving(false);
    }
  });

  return (
    <form onSubmit={submit} noValidate>
      <div className="profile__narrow">
        <PasswordField
          label="Current password"
          autoComplete="current-password"
          value={values.current}
          onChange={(e) => setField("current", e.target.value)}
          error={errors.current}
        />
        <PasswordField
          label="New password"
          autoComplete="new-password"
          value={values.password}
          onChange={(e) => setField("password", e.target.value)}
          error={errors.password}
        />
        <ul className="profile-rules" aria-label={t("Password rules")}>
          {passwordRules.map((rule) => {
            const ok = rule.test(values.password);
            return (
              <li key={rule.id} className={ok ? "profile-rules__ok" : ""}>
                {t(rule.label)}
                <span className="sr-only"> ({t(ok ? "met" : "not met")})</span>
              </li>
            );
          })}
        </ul>
        <PasswordField
          label="Confirm new password"
          autoComplete="new-password"
          value={values.confirm}
          onChange={(e) => setField("confirm", e.target.value)}
          error={errors.confirm}
        />
      </div>
      <div className="row profile__actions">
        <Button type="submit" variant="primary" icon={<KeyRound size={16} />} disabled={saving}>
          {saving ? "Updating…" : "Update password"}
        </Button>
      </div>
    </form>
  );
}
