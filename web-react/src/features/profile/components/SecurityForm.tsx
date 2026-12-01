import { KeyRound } from "lucide-react";
import PasswordField from "../../../shared/components/forms/PasswordField";
import { useToast } from "../../../shared/components/feedback/toast-context";
import Button from "../../../shared/components/ui/Button";
import { useForm } from "../../../shared/hooks/useForm";
import { passwordRules } from "../../auth/utils/validation";
import type { SecurityFormValues } from "../types/profile";
import { validateSecurity } from "../utils/validation";
import { NOT_SAVED_NOTE } from "./constants";

const empty: SecurityFormValues = { current: "", password: "", confirm: "" };

// Security tab: change password. The rule list ticks off as the user types.
export default function SecurityForm() {
  const { showToast } = useToast();
  const { values, errors, setField, handleSubmit, reset } = useForm(empty, validateSecurity);

  const submit = handleSubmit(() => {
    showToast(`New password is valid. ${NOT_SAVED_NOTE}`, "info");
    reset(); // never keep passwords in the form after submitting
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
        <ul className="profile-rules" aria-label="Password rules">
          {passwordRules.map((rule) => {
            const ok = rule.test(values.password);
            return (
              <li key={rule.id} className={ok ? "profile-rules__ok" : ""}>
                {rule.label}
                <span className="sr-only">{ok ? " (met)" : " (not met)"}</span>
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
        <Button type="submit" variant="primary" icon={<KeyRound size={16} />}>
          Update password
        </Button>
      </div>
    </form>
  );
}
