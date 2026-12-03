import { getJson, putJson } from "../../../services/api";
import { mapUser } from "../../../services/mdms";
import type { UserDto } from "../../../services/mdms";
import type { User } from "../../../shared/types/models";
import type { NotificationPrefs, ProfileFormValues } from "../types/profile";

const userPath = (userId: string) => `/users/${encodeURIComponent(userId)}`;

// The account shown on the profile page.
export const getProfile = async (userId: string, signal?: AbortSignal): Promise<User> =>
  mapUser(await getJson<UserDto>(userPath(userId), undefined, signal));

// The user's saved Email/SMS choices; the API returns the Enterprise defaults until they save.
export const getNotificationPrefs = (userId: string, signal?: AbortSignal) =>
  getJson<NotificationPrefs>(`${userPath(userId)}/notification-preferences`, undefined, signal);

// PUT /api/v1/users/{id}/profile. A 409 means another account already uses the email.
export const saveProfile = async (userId: string, v: ProfileFormValues): Promise<User> =>
  mapUser(
    await putJson<UserDto>(`${userPath(userId)}/profile`, {
      name: v.name.trim(),
      email: v.email.trim(),
      phone: v.phone.trim() || null,
    }),
  );

// PUT /api/v1/users/{id}/notification-preferences
export const saveNotificationPrefs = (userId: string, prefs: NotificationPrefs) =>
  putJson<NotificationPrefs>(`${userPath(userId)}/notification-preferences`, prefs);
