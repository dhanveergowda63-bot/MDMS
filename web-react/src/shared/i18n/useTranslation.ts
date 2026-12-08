import { useSyncExternalStore } from "react";
import { getLanguage, setLanguage, subscribeLanguage, translate, translateNode } from "./i18n";

/**
 * Use in every component that shows text: it re-renders the component when the
 * language changes in the header.
 *   const { t } = useTranslation();
 *   <h2>{t("Recent bills")}</h2>
 */
export function useTranslation() {
  const language = useSyncExternalStore(subscribeLanguage, getLanguage);
  return { t: translate, tn: translateNode, language, setLanguage };
}
