import { useState } from "react";
import { Outlet, useNavigation } from "react-router-dom";
import Header from "./Header";
import Sidebar from "./Sidebar";
import { menuConfig } from "./menuConfig";
import type { AppRole } from "./menuConfig";
import type { LayoutContext } from "./layout-context";
import { useCurrentUser } from "../auth/auth-context";
import { appRoleOf } from "../auth/types";
import { useLocalisation } from "../hooks/useLocalisation";
import Loader from "../components/feedback/Loader";
import { useTranslation } from "../i18n/useTranslation";
import "./layout.css";

const COLLAPSED_KEY = "mdms.sidebarCollapsed";
const MOBILE_QUERY = "(max-width: 900px)";

function readStorage(key: string): string | null {
  try {
    return localStorage.getItem(key);
  } catch {
    return null;
  }
}
function writeStorage(key: string, value: string) {
  try {
    localStorage.setItem(key, value);
  } catch {
    // Not critical: only remembers UI preferences.
  }
}

interface AppLayoutProps {
  // Omit for pages shared by all roles (e.g. /profile): the signed-in user's role area is used.
  role?: AppRole;
}

export default function AppLayout({ role }: AppLayoutProps) {
  const user = useCurrentUser();
  const activeRole = role ?? appRoleOf[user.role];
  const [mobileOpen, setMobileOpen] = useState(false);
  const [collapsed, setCollapsed] = useState(() => readStorage(COLLAPSED_KEY) === "true");
  const navigation = useNavigation();
  const { t } = useTranslation();
  // Enterprise time zone and currency for every date and amount on the pages.
  const localisationReady = useLocalisation();

  const toggleMenu = () => {
    if (window.matchMedia(MOBILE_QUERY).matches) {
      setMobileOpen((open) => !open);
      return;
    }
    const next = !collapsed;
    setCollapsed(next);
    writeStorage(COLLAPSED_KEY, String(next));
  };

  return (
    <div className={`app ${collapsed ? "app--collapsed" : ""}`}>
      {navigation.state === "loading" && <div className="app-progress" role="progressbar" aria-label={t("Loading page")} />}
      <Header role={activeRole} onMenuClick={toggleMenu} />
      <Sidebar
        items={menuConfig[activeRole]}
        collapsed={collapsed}
        mobileOpen={mobileOpen}
        onClose={() => setMobileOpen(false)}
      />
      <main className="app-main">
        {/* Pages read the role with useLayoutContext() (see layout-context.ts). */}
        {localisationReady ? (
          <Outlet context={{ role: activeRole } satisfies LayoutContext} />
        ) : (
          <Loader label={t("Loading settings…")} />
        )}
      </main>
    </div>
  );
}
