import type { ReactNode } from "react";
import { Moon, Sun, Zap } from "lucide-react";
import { useTheme } from "../../../shared/theme/theme-context";
import { LANGUAGES, isLanguage } from "../../../shared/i18n/i18n";
import { useTranslation } from "../../../shared/i18n/useTranslation";
import "./auth.css";

interface AuthLayoutProps {
  title: string;
  subtitle?: string;
  children: ReactNode;
  splitScreen?: boolean;
}

export default function AuthLayout({
  title,
  subtitle,
  children,
  splitScreen = false,
}: AuthLayoutProps) {
  const { theme, toggleTheme } = useTheme();
  const { t, language, setLanguage } = useTranslation();
  const themeLabel = theme === "dark" ? t("Switch to light theme") : t("Switch to dark theme");
  const brand = (
    <div className="auth-brand">
      <span className="auth-brand__mark" aria-hidden="true"><Zap size={22} /></span>
      <span>MDMS</span>
    </div>
  );

  return (
    <div className={`auth-page${splitScreen ? " auth-page--split" : ""}`}>
      {splitScreen && (
        <aside className="login-identity" aria-label="MDMS">
          {brand}
          <p className="login-identity__title">{t("Meter Data Management System")}</p>
          <svg
            className="login-identity__art"
            viewBox="0 0 600 260"
            fill="none"
            preserveAspectRatio="xMidYMid slice"
            aria-hidden="true"
          >
            {Array.from({ length: 12 }, (_, index) => (
              <path
                key={index}
                d={`M -40 ${110 + index * 13} C 120 ${-100 + index * 25}, 320 ${380 - index * 14}, 640 ${20 + index * 16}`}
                stroke="currentColor"
                strokeWidth="1.2"
                strokeOpacity={0.08 + index * 0.035}
              />
            ))}
          </svg>
        </aside>
      )}
      <div className="auth-pane">
        <div className="auth-pane__toolbar">
          <select
            className="auth-language"
            aria-label={t("Language")}
            value={language}
            onChange={(e) => isLanguage(e.target.value) && setLanguage(e.target.value)}
          >
            {LANGUAGES.map((l) => (
              <option key={l.value} value={l.value} lang={l.value}>
                {l.label}
              </option>
            ))}
          </select>
          <button type="button" className="icon-btn auth-theme" onClick={toggleTheme} aria-label={themeLabel} title={themeLabel}>
            {theme === "dark" ? <Sun size={18} /> : <Moon size={18} />}
          </button>
        </div>
        <div className="auth-content">
          <header className="auth-content__brand">
            {brand}
            <p>{t("Meter Data Management System")}</p>
          </header>
          <main className="auth-card">
            <h1 className="auth-card__title">{t(title)}</h1>
            {subtitle && <p className="auth-card__subtitle">{t(subtitle)}</p>}
            {children}
          </main>
        </div>
      </div>
    </div>
  );
}
