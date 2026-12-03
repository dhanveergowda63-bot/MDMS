import { getJson } from "../../../services/api";
import { mapUser } from "../../../services/mdms";
import type { UserDto } from "../../../services/mdms";
import type { User } from "../../../shared/types/models";
import type { NotificationPrefs } from "../types/profile";

interface EnterpriseNotificationDefaults {
  notificationDefaults: NotificationPrefs & { inApp: boolean };
}

// The account shown on the profile page.
export const getProfile = async (userId: string, signal?: AbortSignal): Promise<User> =>
  mapUser(await getJson<UserDto>(`/users/${encodeURIComponent(userId)}`, undefined, signal));

// Users have no saved preferences yet (Phase 1), so the toggles start from the
// organisation-wide defaults that the Enterprise sets.
export const getNotificationDefaults = async (signal?: AbortSignal): Promise<NotificationPrefs> => {
  const settings = await getJson<EnterpriseNotificationDefaults>("/enterprise-settings", undefined, signal);
  return { email: settings.notificationDefaults.email, sms: settings.notificationDefaults.sms };
};
