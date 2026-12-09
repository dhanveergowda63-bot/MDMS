import "../components/feedback/feedback.css";
import { useTranslation } from "../i18n/useTranslation";

export default function NotFound() {
  const { t } = useTranslation();
  return (
    <main className="utility-page">
      <section className="card utility-page__card">
        <p className="utility-page__code mono">404</p>
        <h1>{t("Page not found")}</h1>
      </section>
    </main>
  );
}
