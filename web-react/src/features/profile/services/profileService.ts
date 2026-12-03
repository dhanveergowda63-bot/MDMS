import API from "../../../services/http";
import { getJson, V1 } from "../../../services/api";
import { mapUser } from "../../../services/mdms";
import type { UserDto } from "../../../services/mdms";
import type { User } from "../../../shared/types/models";
import type { NotificationPrefs } from "../types/profile";

interface EnterpriseNotificationDefaults {
  notificationDefaults: NotificationPrefs & { inApp: boolean };
}

// The signed-in user's own account (the API takes the id from the token).
export const getProfile = async (signal?: AbortSignal): Promise<User> =>
  mapUser(await getJson<UserDto>("/me", undefined, signal));

// PUT /api/v1/me: name and phone only; the email is the login and is not edited here.
// PUT /api/v1/me/password: 204, or 400 with the broken rules / a wrong current password.
export const changePassword = async (currentPassword: string, newPassword: string): Promise<void> => {
  await API.put(`${V1}/me/password`, { currentPassword, newPassword });
};

export const updateProfile = async (changes: { name: string; phone: string }): Promise<User> =>
  mapUser((await API.put<UserDto>(`${V1}/me`, changes)).data);

// Users have no saved preferences yet (Phase 1), so the toggles start from the
// organisation-wide defaults that the Enterprise sets.
export const getNotificationDefaults = async (signal?: AbortSignal): Promise<NotificationPrefs> => {
  const settings = await getJson<EnterpriseNotificationDefaults>("/enterprise-settings", undefined, signal);
  return { email: settings.notificationDefaults.email, sms: settings.notificationDefaults.sms };
};
