import { getJson, putJson } from "../../../services/api";
import { configureFormatting } from "../../../shared/utils/format";
import { applyDefaultLanguage } from "../../../shared/i18n/i18n";
import type { EnterpriseSettings } from "../types/enterprise";
import type { SettingsFormValues } from "../utils/settingsValidation";

export const getEnterpriseSettings = () => getJson<EnterpriseSettings>("/enterprise-settings");

// PUT /api/v1/enterprise-settings. The form keeps numbers as text, so they are converted here.
// The new time zone and currency apply straight away (shared/utils/format.ts).
export const saveEnterpriseSettings = async (v: SettingsFormValues) => {
  const saved = await putJson<EnterpriseSettings>("/enterprise-settings", {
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
  configureFormatting(saved.localisation);
  applyDefaultLanguage(saved.localisation.defaultLanguage);
  return saved;
};
