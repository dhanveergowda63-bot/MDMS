import { useState } from "react";
import type { ChangeEvent, FormEvent } from "react";
import { Link, useNavigate, useSearchParams } from "react-router-dom";
import Input from "../../../shared/components/forms/Input";
import PasswordField from "../../../shared/components/forms/PasswordField";
import Checkbox from "../../../shared/components/forms/Checkbox";
import { useAuth } from "../../../shared/auth/auth-context";
import { safeReturnTo } from "../../../shared/auth/redirect";
import { homePath } from "../../../shared/auth/types";
import { authMode, LoginError } from "../services/authService";
import type { LoginErrorKind } from "../services/authService";
import { validateLogin } from "../utils/validation";
import type { LoginFormErrors, LoginFormValues } from "../types/auth";
import { useTranslation } from "../../../shared/i18n/useTranslation";
import "./auth.css";

const initialValues: LoginFormValues = {
  email: "",
  password: "",
  remember: false,
};

// Fallbacks; a 401 from the API carries its own reason, shown instead of "invalid".
const loginMessages: Record<LoginErrorKind, string> = {
  invalid: "Email or password is incorrect. After 5 failed attempts the account is locked for 15 minutes.",
  rate_limited: "Too many attempts. Wait a minute and try again.",
  network: "Cannot reach the server. Check your connection and try again.",
  server: "Something went wrong on the server. Please try again.",
};

export default function LoginForm() {
  const [values, setValues] = useState<LoginFormValues>(initialValues);
  const [errors, setErrors] = useState<LoginFormErrors>({});
  const [formError, setFormError] = useState<string | null>(null);
  const [submitting, setSubmitting] = useState(false);
  const { login } = useAuth();
  const navigate = useNavigate();
  const [params] = useSearchParams();
  const { t } = useTranslation();

  const handleChange = (e: ChangeEvent<HTMLInputElement>) => {
    const { name, value, type, checked } = e.target;
    setValues((prev) => ({
      ...prev,
      [name]: type === "checkbox" ? checked : value,
    }));
    setErrors((prev) => ({ ...prev, [name]: undefined }));
    setFormError(null);
  };

  const handleSubmit = async (e: FormEvent<HTMLFormElement>) => {
    e.preventDefault();
    const found = validateLogin(values);
    setErrors(found);
    if (Object.keys(found).length > 0 || submitting) return;

    setSubmitting(true);
    setFormError(null);
    try {
      const session = await login(values.email, values.password, values.remember);
      // Push, not replace: Back from the dashboard lands on /login, which sends a signed-in user forward again.
      navigate(safeReturnTo(params.get("returnTo")) ?? homePath(session.user.role));
    } catch (error) {
      setFormError(
        error instanceof LoginError ? (error.reason ?? loginMessages[error.kind]) : loginMessages.server,
      );
      setValues((prev) => ({ ...prev, password: "" }));
      setSubmitting(false);
    }
  };

  return (
    <form onSubmit={handleSubmit} noValidate>
      <Input
        label="Email"
        name="email"
        type="email"
        placeholder="user@gmail.com"
        autoComplete="email"
        value={values.email}
        onChange={handleChange}
        error={errors.email}
      />
      <PasswordField
        label="Password"
        name="password"
        autoComplete="current-password"
        value={values.password}
        onChange={handleChange}
        error={errors.password}
      />

      <div className="auth-row">
        <Checkbox
          label="Remember me"
          name="remember"
          checked={values.remember}
          onChange={handleChange}
        />
        <Link to="/forgot-password" className="auth-link">
          {t("Forgot password?")}
        </Link>
      </div>

      <button type="submit" className="auth-btn" disabled={submitting}>
        {submitting ? t("Signing in…") : t("Login")}
      </button>

      {formError && (
        <p className="auth-error" role="alert">
          {t(formError)}
        </p>
      )}

      {authMode === "mock" && (
        <p className="auth-info">
          {t("Dev mock login: any password works for a seeded email.")}
        </p>
      )}
    </form>
  );
}
