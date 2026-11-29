import { fetchOne } from "../../../services/query";
import type { User } from "../../../shared/types/models";
import type { NotificationPrefs } from "../types/profile";

interface EnterpriseNotificationDefaults {
  notificationDefaults: NotificationPrefs & { inApp: boolean };
}

// The account shown on the profile page.
export const getProfile = (userId: string, signal?: AbortSignal) =>
  fetchOne<User>(`/users/${encodeURIComponent(userId)}`, signal);

// Users have no saved preferences yet (Phase 1), so the toggles start from the
// organisation-wide defaults that the Enterprise sets.
export const getNotificationDefaults = async (signal?: AbortSignal): Promise<NotificationPrefs> => {
  const settings = await fetchOne<EnterpriseNotificationDefaults>("/enterpriseSettings", signal);
  return { email: settings.notificationDefaults.email, sms: settings.notificationDefaults.sms };
};
