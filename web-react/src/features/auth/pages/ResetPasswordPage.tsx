import { useState } from "react";
import { Link, useParams } from "react-router-dom";
import Loader from "../../../shared/components/feedback/Loader";
import { useApi } from "../../../shared/hooks/useApi";
import AuthLayout from "../components/AuthLayout";
import ResetLinkMessage from "../components/ResetLinkMessage";
import ResetPasswordForm from "../components/ResetPasswordForm";
import { checkResetToken } from "../services/passwordResetService";
import type { ResetLinkProblem } from "../types/auth";
import { useTranslation } from "../../../shared/i18n/useTranslation";

export default function ResetPasswordPage() {
  // The token is the last part of the link: /reset-password/<token>
  const { token = "" } = useParams();
  const [done, setDone] = useState(false);
  const { t } = useTranslation();
  // Set if the link stops working while the form is open.
  const [problem, setProblem] = useState<ResetLinkProblem | null>(null);

  // Ask the server about the link as soon as the page opens.
  const {
    data: status,
    loading,
    error,
  } = useApi((signal) => checkResetToken(token, signal), token);

  if (done) {
    return (
      <AuthLayout title="Password updated">
        <p className="auth-message">
          {t("Your password has been changed. You can now log in with your new password.")}
        </p>
        <Link to="/login" className="auth-btn auth-btn--link">
          {t("Go to Login")}
        </Link>
      </AuthLayout>
    );
  }

  if (loading) {
    return (
      <AuthLayout title="Reset password">
        <Loader label="Checking your link…" />
      </AuthLayout>
    );
  }

  if (error) {
    return (
      <AuthLayout title="Reset password">
        <p className="auth-error" role="alert">
          {t("We couldn't check this link right now. Please refresh the page to try again.")}
        </p>
        <div className="auth-center">
          <Link to="/login" className="auth-link">
            {t("Back to Login")}
          </Link>
        </div>
      </AuthLayout>
    );
  }

  const linkProblem =
    problem ?? (status && status !== "valid" ? status : null);
  if (linkProblem) return <ResetLinkMessage problem={linkProblem} />;

  return (
    <AuthLayout
      title="Reset password"
      subtitle="Choose a new password for your account"
    >
      <ResetPasswordForm
        token={token}
        onDone={() => setDone(true)}
        onLinkProblem={setProblem}
      />
    </AuthLayout>
  );
}