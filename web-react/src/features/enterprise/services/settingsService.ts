import { getJson, putJson } from "../../../services/api";
import type { EnterpriseSettings } from "../types/enterprise";
import type { SettingsFormValues } from "../utils/settingsValidation";

export const getEnterpriseSettings = () => getJson<EnterpriseSettings>("/enterprise-settings");

// PUT /api/v1/enterprise-settings. The form keeps numbers as text, so they are converted here.
export const saveEnterpriseSettings = (v: SettingsFormValues) =>
  putJson<EnterpriseSettings>("/enterprise-settings", {
    meterReadingsMonths: Number(v.meterReadingsMonths),
    alertsMonths: Number(v.alertsMonths),
    autoLogoutMinutes: Number(v.autoLogoutMinutes),
    auditLogRetentionDays: Number(v.auditLogRetentionDays),
    timeZone: v.timeZone,
    defaultLanguage: v.defaultLanguage,
    currency: v.currency,
    email: v.email,
    sms: v.sms,
    inApp: v.inApp,
  });
