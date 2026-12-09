import { useOutletContext } from "react-router-dom";
import type { AppRole } from "./menuConfig";

// What AppLayout shares with the page inside it (through <Outlet context>).
export interface LayoutContext {
  unreadNotifications: number;
  role: AppRole; // the role area the user is in, e.g. for the shared /profile page
}

export const useLayoutContext = () => useOutletContext<LayoutContext>();
