import { useState } from "react";
import { Link } from "react-router-dom";
import { Menu, Moon, Sun } from "lucide-react";
import { useTheme } from "../theme/theme-context";
import { useCurrentUser } from "../auth/auth-context";
import { alertsPath, menuConfig, roleLabels } from "./menuConfig";
import type { AppRole } from "./menuConfig";
import ProfileMenu from "./ProfileMenu";
import NotificationBell from "./NotificationBell";



const languages = [
  { value: "en", label: "EN" },
  { value: "hi", label: "हिन्दी" },
  { value: "kn", label: "ಕನ್ನಡ" },
];

interface HeaderProps {
  role: AppRole;
  onMenuClick: () => void;
}

export default function Header({ role, onMenuClick }: HeaderProps) {
  const { theme, toggleTheme } = useTheme();
  const account = useCurrentUser();
  // Screen only: translations come in a later phase.
  const [language, setLanguage] = useState("en");
  const nextTheme = theme === "dark" ? "light" : "dark";

  return (
    <header className="app-header">
      <button
        type="button"
        className="icon-btn"
        onClick={onMenuClick}
        aria-label="Toggle navigation"
      >
        <Menu size={20} />
      </button>
      <div className="app-header__identity">
        <Link to={menuConfig[role][0].to} className="app-header__brand">MDMS</Link>
        <span className="app-header__role">{roleLabels[role]}</span>
      </div>

      <div className="app-header__right">
        <NotificationBell userId={account.id} alertsPath={alertsPath[role]} />
        <button
          type="button"
          className="icon-btn"
          onClick={toggleTheme}
          aria-label={`Switch to ${nextTheme} theme`}
          title={`Switch to ${nextTheme} theme`}
        >
          {theme === "dark" ? <Sun size={20} /> : <Moon size={20} />}
        </button>
        <label className="sr-only" htmlFor="language-select">
          Language
        </label>
        <select
          id="language-select"
          className="app-header__language"
          value={language}
          onChange={(e) => setLanguage(e.target.value)}
        >
          {languages.map((l) => (
            <option key={l.value} value={l.value}>
              {l.label}
            </option>
          ))}
        </select>
        <ProfileMenu
          account={account}
          roleLabel={roleLabels[role]}
        />
      </div>
    </header>
  );
}
