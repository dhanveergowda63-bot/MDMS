import { createBrowserRouter, Navigate } from "react-router-dom";
import type { ComponentType } from "react";
import ServerError from "../shared/pages/ServerError";
import AppLayout from "../shared/layout/AppLayout";
import Loader from "../shared/components/feedback/Loader";
import RequireAuth from "../shared/auth/RequireAuth";

// Turns a dynamic import into a lazy-loaded route
const page = (load: () => Promise<{ default: ComponentType }>) => ({
  lazy: async () => ({ Component: (await load()).default }),
});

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
            <AppLayout role="user" />
          </RequireAuth>
        ),
        children: [
          { index: true, element: <Navigate to="dashboard" replace /> },
          {
            path: "dashboard",
            ...page(() => import("../features/end-user/pages/Dashboard")),
          },
          {
            path: "bills",
            ...page(() => import("../features/end-user/pages/BillsPage")),
          },
          {
            path: "bills/:billId",
            ...page(() => import("../features/end-user/pages/BillDetailsPage")),
          },
                    {
            path: "bills/:billId/pay",
            ...page(() => import("../features/end-user/pages/PayBillPage")),
          },
          {
            path: "payments",
            ...page(() => import("../features/end-user/pages/PaymentHistoryPage")),
          },
          {
            path: "payments/:paymentId",
            ...page(() => import("../features/end-user/pages/PaymentResultPage")),
          },
          {
            path: "meter-data",
            ...page(() => import("../features/end-user/pages/MeterDataPage")),
          },
          {
            path: "alerts",
            ...page(() => import("../features/end-user/pages/AlertsPage")),
          },
        ],
      },

      // Zone admin
      {
        path: "/zone",
        element: (
          <RequireAuth roles={["zone_admin"]}>
            <AppLayout role="zone" />
          </RequireAuth>
        ),
        children: [
          { index: true, element: <Navigate to="dashboard" replace /> },
          {
            path: "dashboard",
            ...page(() => import("../features/zone/pages/ZoneDashboard")),
          },
          {
            path: "meters",
            ...page(() => import("../features/zone/pages/MeterManagement")),
          },
          {
            path: "meters/:meterId",
            ...page(() => import("../features/zone/pages/MeterDetails")),
          },
          {
            path: "users",
            ...page(() => import("../features/zone/pages/UserManagement")),
          },
          {
            path: "reports",
            ...page(() => import("../features/zone/pages/Reports")),
          },
          {
            path: "alerts",
            ...page(() => import("../features/zone/pages/Alerts")),
          },
          {
            path: "settings",
            ...page(() => import("../features/zone/pages/Settings")),
          },
        ],
      },

      // Enterprise
      {
        path: "/enterprise",
        element: (
          <RequireAuth roles={["enterprise"]}>
            <AppLayout role="enterprise" />
          </RequireAuth>
        ),
        children: [
          { index: true, element: <Navigate to="dashboard" replace /> },
          {
            path: "dashboard",
            ...page(
              () => import("../features/enterprise/pages/EnterpriseDashboard"),
            ),
          },
          {
            path: "zones",
            ...page(
              () => import("../features/enterprise/pages/ZoneManagementPage"),
            ),
          },
          {
            path: "zones/:zoneId",
            ...page(
              () => import("../features/enterprise/pages/ZoneDetailsPage"),
            ),
          },
          {
            path: "meters",
            ...page(
              () => import("../features/enterprise/pages/MeterManagementPage"),
            ),
          },
          {
            path: "meters/:meterId",
            ...page(() => import("../features/zone/pages/MeterDetails")),
          },
          {
            path: "users",
            ...page(
              () =>
                import("../features/enterprise/pages/UserRoleManagementPage"),
            ),
          },
          {
            path: "billing",
            ...page(() => import("../features/enterprise/pages/BillingPage")),
          },
          {
            path: "alerts",
            ...page(() => import("../features/enterprise/pages/AlertsPage")),
          },
          {
            path: "audit-logs",
            ...page(() => import("../features/enterprise/pages/AuditLogsPage")),
          },
          {
            path: "reports",
            ...page(() => import("../features/enterprise/pages/ReportsPage")),
          },
          {
            path: "settings",
            ...page(() => import("../features/enterprise/pages/SettingsPage")),
          },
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
        children: [{ index: true, ...page(() => import("../features/profile/pages/ProfilePage")) }],
      },

      // Unknown addresses
      { path: "*", ...page(() => import("../shared/pages/NotFound")) },
    ],
  },
]);

export default router;
