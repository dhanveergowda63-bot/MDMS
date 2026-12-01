import { useEffect, useState } from "react";
import { Link, useNavigate } from "react-router-dom";
import { requestPasswordReset } from "../services/passwordResetService";
import "./auth.css";

// Seconds the user must wait before sending the link again.
const RESEND_WAIT_SECONDS = 30;

interface CheckEmailPanelProps {
  email: string;
}

export default function CheckEmailPanel({ email }: CheckEmailPanelProps) {
  const [sending, setSending] = useState(false);
  const [resent, setResent] = useState(false);
  const [failed, setFailed] = useState(false);
  // Starts locked, because a link was sent a moment ago.
  const [wait, setWait] = useState(RESEND_WAIT_SECONDS);
  const navigate = useNavigate();

  // Counts down one second at a time while the button is locked.
  useEffect(() => {
    if (wait === 0) return;
    const timer = setTimeout(() => setWait((s) => s - 1), 1000);
    return () => clearTimeout(timer);
  }, [wait]);

  const handleResend = async () => {
    setSending(true);
    setResent(false);
    setFailed(false);
    try {
      await requestPasswordReset(email);
      setResent(true);
      setWait(RESEND_WAIT_SECONDS);
    } catch {
      setFailed(true);
    } finally {
      setSending(false);
    }
  };

  return (
    <div>
      <p className="auth-message">
        If an account exists for <strong>{email}</strong>, we've sent a link
        to reset its password.
      </p>
      <p className="auth-note">
        The link is valid for 30 minutes and works once.
      </p>

      <button
        type="button"
        className="auth-btn"
        onClick={handleResend}
        disabled={sending || wait > 0}
      >
        {sending
          ? "Sending…"
          : wait > 0
            ? `Resend email in ${wait}s`
            : "Resend email"}
      </button>
      {resent && (
        <p className="auth-info" role="status">
          We've sent the link again.
        </p>
      )}
      {failed && (
        <p className="auth-error" role="alert">
          We couldn't resend the link. Please try again.
        </p>
      )}

      <div className="auth-center">
        <Link to="/login" className="auth-link">
          Back to Login
        </Link>
      </div>

      {/* TEMPORARY: stands in for the link in the email until the mail service works */}
      <button
        type="button"
        className="auth-btn auth-btn--secondary"
        onClick={() => navigate("/reset-password/demo-token")}
      >
        Demo: open reset link
      </button>
    </div>
  );
}