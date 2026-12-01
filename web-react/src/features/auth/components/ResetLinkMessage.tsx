import { Link } from "react-router-dom";
import AuthLayout from "./AuthLayout";
import type { ResetLinkProblem } from "../types/auth";
import "./auth.css";

const TITLES: Record<ResetLinkProblem, string> = {
  expired: "Link expired",
  used: "Link already used",
  invalid: "Link not valid",
};

const MESSAGES: Record<ResetLinkProblem, string> = {
  expired:
    "Reset links are valid for 30 minutes, and this one has expired. Request a new link to continue.",
  used: "This link has already been used, and each link works only once. If you still need to change your password, request a new link.",
  invalid:
    "This link isn't valid. Check that you opened the whole link from the email, or request a new one.",
};

interface ResetLinkMessageProps {
  problem: ResetLinkProblem;
}

export default function ResetLinkMessage({ problem }: ResetLinkMessageProps) {
  return (
    <AuthLayout title={TITLES[problem]}>
      <p className="auth-message">{MESSAGES[problem]}</p>
      <Link to="/forgot-password" className="auth-btn auth-btn--link">
        Request a new link
      </Link>
      <div className="auth-center">
        <Link to="/login" className="auth-link">
          Back to Login
        </Link>
      </div>
    </AuthLayout>
  );
}