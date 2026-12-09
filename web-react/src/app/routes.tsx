import { createBrowserRouter, Navigate } from "react-router-dom";
import ServerError from "../shared/pages/ServerError";
import AppLayout from "../shared/layout/AppLayout";
import Loader from "../shared/components/feedback/Loader";
import RequireAuth from "../shared/auth/RequireAuth";
import PreloadPages from "./PreloadPages";
import type { PageLoader } from "./PreloadPages";

// Turns a dynamic import into a lazy-loaded route
const page = (load: PageLoader) => ({
  lazy: async () => ({ Component: (await load()).default }),
});

// One loader per page. The routes use them, and PreloadPages calls them early:
// a module is fetched once, so the later navigation finds it ready.
const userPages = {
  dashboard: () => import("../features/end-user/pages/Dashboard"),
  bills: () => import("../features/end-user/pages/BillsPage"),
  billDetails: () => import("../features/end-user/pages/BillDetailsPage"),
  payBill: () => import("../features/end-user/pages/PayBillPage"),
  payments: () => import("../features/end-user/pages/PaymentHistoryPage"),
  paymentResult: () => import("../features/end-user/pages/PaymentResultPage"),
  meterData: () => import("../features/end-user/pages/MeterDataPage"),
  alerts: () => import("../features/end-user/pages/AlertsPage"),
} satisfies Record<string, PageLoader>;

const zonePages = {
  dashboard: () => import("../features/zone/pages/ZoneDashboard"),
  meters: () => import("../features/zone/pages/MeterManagement"),
  meterDetails: () => import("../features/zone/pages/MeterDetails"),
  users: () => import("../features/zone/pages/UserManagement"),
  reports: () => import("../features/zone/pages/Reports"),
  alerts: () => import("../features/zone/pages/Alerts"),
  settings: () => import("../features/zone/pages/Settings"),
} satisfies Record<string, PageLoader>;

const enterprisePages = {
  dashboard: () => import("../features/enterprise/pages/EnterpriseDashboard"),
  zones: () => import("../features/enterprise/pages/ZoneManagementPage"),
  zoneDetails: () => import("../features/enterprise/pages/ZoneDetailsPage"),
  meters: () => import("../features/enterprise/pages/MeterManagementPage"),
  meterDetails: () => import("../features/zone/pages/MeterDetails"),
  users: () => import("../features/enterprise/pages/UserRoleManagementPage"),
  billing: () => import("../features/enterprise/pages/BillingPage"),
  alerts: () => import("../features/enterprise/pages/AlertsPage"),
  auditLogs: () => import("../features/enterprise/pages/AuditLogsPage"),
  reports: () => import("../features/enterprise/pages/ReportsPage"),
  settings: () => import("../features/enterprise/pages/SettingsPage"),
} satisfies Record<string, PageLoader>;

const profilePage: PageLoader = () => import("../features/profile/pages/ProfilePage");

// Profile is reachable from every area, so each list includes it
const userPagesPreload = [...Object.values(userPages), profilePage];
const zonePagesPreload = [...Object.values(zonePages), profilePage];
const enterprisePagesPreload = [...Object.values(enterprisePages), profilePage];

const router = createBrowserRouter([
  {
    errorElement: <ServerError />,
    hydrateFallbackElement: <Loader fullPage />,
    children: [
      { path: "/", element: <Navigate to="/login" replace /> },

      // Auth
      {
        path: "/login",
        ...page(() => import("../features/auth/pages/LoginPage")),
      },
      {
        path: "/session-expired",
        ...page(() => import("../shared/pages/SessionExpired")),
      },
      {
        path: "/forgot-password",
        ...page(() => import("../features/auth/pages/ForgotPasswordPage")),
      },
      {
        path: "/reset-password/:token",
        ...page(() => import("../features/auth/pages/ResetPasswordPage")),
      },

      // End-user
      {
        path: "/user",
        element: (
          <RequireAuth roles={["customer"]}>
            <PreloadPages pages={userPagesPreload} />
            <AppLayout role="user" />
          </RequireAuth>
        ),
        children: [
          { index: true, element: <Navigate to="dashboard" replace /> },
          { path: "dashboard", ...page(userPages.dashboard) },
          { path: "bills", ...page(userPages.bills) },
          { path: "bills/:billId", ...page(userPages.billDetails) },
          { path: "bills/:billId/pay", ...page(userPages.payBill) },
          { path: "payments", ...page(userPages.payments) },
          { path: "payments/:paymentId", ...page(userPages.paymentResult) },
          { path: "meter-data", ...page(userPages.meterData) },
          { path: "alerts", ...page(userPages.alerts) },
        ],
      },

      // Zone admin
      {
        path: "/zone",
        element: (
          <RequireAuth roles={["zone_admin"]}>
            <PreloadPages pages={zonePagesPreload} />
            <AppLayout role="zone" />
          </RequireAuth>
        ),
        children: [
          { index: true, element: <Navigate to="dashboard" replace /> },
          { path: "dashboard", ...page(zonePages.dashboard) },
          { path: "meters", ...page(zonePages.meters) },
          { path: "meters/:meterId", ...page(zonePages.meterDetails) },
          { path: "users", ...page(zonePages.users) },
          { path: "reports", ...page(zonePages.reports) },
          { path: "alerts", ...page(zonePages.alerts) },
          { path: "settings", ...page(zonePages.settings) },
        ],
      },

      // Enterprise
      {
        path: "/enterprise",
        element: (
          <RequireAuth roles={["enterprise"]}>
            <PreloadPages pages={enterprisePagesPreload} />
            <AppLayout role="enterprise" />
          </RequireAuth>
        ),
        children: [
          { index: true, element: <Navigate to="dashboard" replace /> },
          { path: "dashboard", ...page(enterprisePages.dashboard) },
          { path: "zones", ...page(enterprisePages.zones) },
          { path: "zones/:zoneId", ...page(enterprisePages.zoneDetails) },
          { path: "meters", ...page(enterprisePages.meters) },
          { path: "meters/:meterId", ...page(enterprisePages.meterDetails) },
          { path: "users", ...page(enterprisePages.users) },
          { path: "billing", ...page(enterprisePages.billing) },
          { path: "alerts", ...page(enterprisePages.alerts) },
          { path: "audit-logs", ...page(enterprisePages.auditLogs) },
          { path: "reports", ...page(enterprisePages.reports) },
          { path: "settings", ...page(enterprisePages.settings) },
        ],
      },

      // Profile & Settings: one page for all roles. With no role prop, AppLayout
      // shows the sidebar of the signed-in user's role.
      {
        path: "/profile",
        element: (
          <RequireAuth>
            <AppLayout />
          </RequireAuth>
        ),
        children: [{ index: true, ...page(profilePage) }],
      },

      // Unknown addresses
      { path: "*", ...page(() => import("../shared/pages/NotFound")) },
    ],
  },
]);

export default router;
