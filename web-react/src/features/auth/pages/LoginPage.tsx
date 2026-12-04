import { Navigate, useSearchParams } from "react-router-dom";
import { useAuth } from "../../../shared/auth/auth-context";
import { safeReturnTo } from "../../../shared/auth/redirect";
import { homePath } from "../../../shared/auth/types";
import AuthLayout from "../components/AuthLayout";
import LoginForm from "../components/LoginForm";

export default function LoginPage() {
  const { user } = useAuth();
  const [params] = useSearchParams();

  // Already signed in: go where the user was heading, or to their dashboard.
  if (user) {
    return <Navigate to={safeReturnTo(params.get("returnTo")) ?? homePath(user.role)} replace />;
  }

  return (
    <AuthLayout title="Login" subtitle="Sign in to your MDMS account" splitScreen>
      <LoginForm />
    </AuthLayout>
  );
}
