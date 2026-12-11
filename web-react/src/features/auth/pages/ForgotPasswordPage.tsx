import { useState } from "react";
import { Navigate } from "react-router-dom";
import { useAuth } from "../../../shared/auth/auth-context";
import { homePath } from "../../../shared/auth/types";
import AuthLayout from "../components/AuthLayout";
import ForgotPasswordForm from "../components/ForgotPasswordForm";
import CheckEmailPanel from "../components/CheckEmailPanel";

export default function ForgotPasswordPage() {
  const { user } = useAuth();
  const [sentTo, setSentTo] = useState<string | null>(null);

  // Signed in (e.g. came back here with Back after logging in): stay in the app.
  if (user) return <Navigate to={homePath(user.role)} replace />;

  return sentTo ? (
    <AuthLayout title="Check your email">
      <CheckEmailPanel email={sentTo} />
    </AuthLayout>
  ) : (
    <AuthLayout
      title="Forgot password?"
      subtitle="Enter your email and we will send you a reset link"
    >
      <ForgotPasswordForm onSent={setSentTo} />
    </AuthLayout>
  );
}
