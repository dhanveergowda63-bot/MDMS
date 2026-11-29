// Form shapes for the shared Profile & Settings page.

export interface ProfileFormValues {
  name: string;
  email: string;
  phone: string;
}

export interface SecurityFormValues {
  current: string;
  password: string;
  confirm: string;
}

export interface NotificationPrefs {
  email: boolean;
  sms: boolean;
}

export type ProfileTab = "profile" | "security" | "notifications";
