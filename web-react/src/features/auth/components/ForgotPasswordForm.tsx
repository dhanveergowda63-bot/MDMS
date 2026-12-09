import { useState } from "react";
import type { FormEvent } from "react";
import { Link } from "react-router-dom";
import Input from "../../../shared/components/forms/Input";
import { requestPasswordReset } from "../services/passwordResetService";
import { validateEmail } from "../utils/validation";
import { useTranslation } from "../../../shared/i18n/useTranslation";
import "./auth.css";

interface ForgotPasswordFormProps {
  onSent: (email: string) => void;
}

export default function ForgotPasswordForm({
  onSent,
}: ForgotPasswordFormProps) {
  const [email, setEmail] = useState("");
  const [error, setError] = useState<string | undefined>();
  const [sending, setSending] = useState(false);
  const [failed, setFailed] = useState(false);
  const { t } = useTranslation();

  const handleSubmit = async (e: FormEvent<HTMLFormElement>) => {
    e.preventDefault();
    const found = validateEmail(email);
    setError(found);
    if (found) return;

    setSending(true);
    setFailed(false);
    try {
      await requestPasswordReset(email.trim());
      onSent(email.trim());
    } catch {
      setFailed(true);
      setSending(false);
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
        value={email}
        onChange={(e) => {
          setEmail(e.target.value);
          setError(undefined);
        }}
        error={error}
      />
      <button type="submit" className="auth-btn" disabled={sending}>
        {sending ? t("Sending…") : t("Send reset link")}
      </button>
      {failed && (
        <p className="auth-error" role="alert">
          {t("We couldn't send the link right now. Please try again.")}
        </p>
      )}
      <div className="auth-center">
        <Link to="/login" className="auth-link">
          {t("Back to Login")}
        </Link>
      </div>
    </form>
  );
}