import API from "../../../services/http";
import { getJson, putJson, V1 } from "../../../services/api";
import { mapUser } from "../../../services/mdms";
import type { UserDto } from "../../../services/mdms";
import type { User } from "../../../shared/types/models";
import type { NotificationPrefs } from "../types/profile";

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

// The signed-in user's saved Email/SMS choices; the Enterprise defaults until they save.
export const getNotificationPrefs = (signal?: AbortSignal) =>
  getJson<NotificationPrefs>("/me/notification-preferences", undefined, signal);

// PUT /api/v1/me/notification-preferences
export const saveNotificationPrefs = (prefs: NotificationPrefs) =>
  putJson<NotificationPrefs>("/me/notification-preferences", prefs);
