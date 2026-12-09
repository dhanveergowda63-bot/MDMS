import { Link } from "react-router-dom";
import { Menu, Moon, Sun } from "lucide-react";
import { useTheme } from "../theme/theme-context";
import { useCurrentUser } from "../auth/auth-context";
import { alertsPath, menuConfig, roleLabels } from "./menuConfig";
import type { AppRole } from "./menuConfig";
import ProfileMenu from "./ProfileMenu";
import NotificationBell from "./NotificationBell";
import { LANGUAGES, isLanguage } from "../i18n/i18n";
import { useTranslation } from "../i18n/useTranslation";

interface HeaderProps {
  role: AppRole;
  onMenuClick: () => void;
  unreadNotifications: number;
}

export default function Header({ role, onMenuClick, unreadNotifications }: HeaderProps) {
  const { theme, toggleTheme } = useTheme();
  const account = useCurrentUser();
  // The chosen language is kept in localStorage and applies to every page (shared/i18n).
  const { t, language, setLanguage } = useTranslation();
  const themeLabel = theme === "dark" ? t("Switch to light theme") : t("Switch to dark theme");

  return (
    <header className="app-header">
      <button
        type="button"
        className="icon-btn"
        onClick={onMenuClick}
        aria-label={t("Toggle navigation")}
      >
        <Menu size={20} />
      </button>
      <div className="app-header__identity">
        <Link to={menuConfig[role][0].to} className="app-header__brand">MDMS</Link>
        <span className="app-header__role">{t(roleLabels[role])}</span>
      </div>

      <div className="app-header__right">
        <NotificationBell userId={account.id} alertsPath={alertsPath[role]} unread={unreadNotifications} />
        <button
          type="button"
          className="icon-btn"
          onClick={toggleTheme}
          aria-label={themeLabel}
          title={themeLabel}
        >
          {theme === "dark" ? <Sun size={20} /> : <Moon size={20} />}
        </button>
        <label className="sr-only" htmlFor="language-select">
          {t("Language")}
        </label>
        <select
          id="language-select"
          className="app-header__language"
          value={language}
          onChange={(e) => isLanguage(e.target.value) && setLanguage(e.target.value)}
        >
          {LANGUAGES.map((l) => (
            <option key={l.value} value={l.value} lang={l.value}>
              {l.label}
            </option>
          ))}
        </select>
        <ProfileMenu
          account={account}
          roleLabel={t(roleLabels[role])}
        />
      </div>
    </header>
  );
}
