import "../components/feedback/feedback.css";
import { useTranslation } from "../i18n/useTranslation";

export default function ServerError() {
  const { t } = useTranslation();
  return (
    <main className="utility-page">
      <section className="card utility-page__card">
        <p className="utility-page__code mono">500</p>
        <h1>{t("Something went wrong")}</h1>
      </section>
    </main>
  );
}
