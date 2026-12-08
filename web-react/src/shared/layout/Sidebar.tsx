import { NavLink } from "react-router-dom";
import type { MenuItem } from "./menuConfig";
import { useTranslation } from "../i18n/useTranslation";

interface SidebarProps {
  items: MenuItem[];
  collapsed: boolean; // desktop: icons only
  mobileOpen: boolean; // small screens: drawer is visible
  onClose: () => void;
}

export default function Sidebar({ items, collapsed, mobileOpen, onClose }: SidebarProps) {
  const { t } = useTranslation();
  return (
    <>
      {mobileOpen && <div className="app-sidebar__backdrop" onClick={onClose} aria-hidden="true" />}
      <aside className={`app-sidebar ${mobileOpen ? "is-open" : ""}`} aria-label={t("Main navigation")}>
        <nav>
          <ul className="app-sidebar__list">
            {items.map(({ label: text, to, icon: Icon }) => {
              const label = t(text);
              return (
                <li key={to}>
                  <NavLink
                    to={to}
                    className={({ isActive }) => `app-sidebar__link ${isActive ? "is-active" : ""}`}
                    aria-label={label}
                    title={collapsed ? label : undefined}
                    onClick={onClose}
                  >
                    <Icon size={18} aria-hidden="true" />
                    <span className="app-sidebar__label">{label}</span>
                  </NavLink>
                </li>
              );
            })}
          </ul>
        </nav>
      </aside>
    </>
  );
}
