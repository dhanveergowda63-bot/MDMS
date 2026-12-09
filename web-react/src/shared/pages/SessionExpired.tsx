import { Link, Navigate, useSearchParams } from "react-router-dom";
import "../components/feedback/feedback.css";
import { useAuth } from "../auth/auth-context";
import { loginPathFor, safeReturnTo } from "../auth/redirect";
import { homePath } from "../auth/types";
import { useTranslation } from "../i18n/useTranslation";

/** Shown after the Enterprise auto-logout ended the session. */
export default function SessionExpired() {
  const { user, idleTimeout } = useAuth();
  const [params] = useSearchParams();
  const { t } = useTranslation();
  if (user) return <Navigate to={homePath(user.role)} replace />;

  const returnTo = safeReturnTo(params.get("returnTo"));
  return (
    <main className="utility-page">
      <section className="card utility-page__card">
        <h1>{t("Session expired")}</h1>
        <p>
          {idleTimeout !== null
            ? t("You were signed out after {minutes} minute(s) without activity.", { minutes: idleTimeout })
            : t("You were signed out because you were inactive for too long.")}{" "}
          {t("Sign in again to continue.")}
        </p>
        <Link to={returnTo ? loginPathFor(returnTo) : "/login"} className="btn btn--md btn--primary">
          {t("Sign in again")}
        </Link>
      </section>
    </main>
  );
}
