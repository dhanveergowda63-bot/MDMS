import API from "../../../services/http";
import { V1, getJson } from "../../../services/api";
import type { EnterpriseSettings } from "../types/enterprise";

export const getEnterpriseSettings = () => getJson<EnterpriseSettings>("/enterprise-settings");

// PUT /api/v1/enterprise-settings: the API takes the sections as flat fields.
export const updateEnterpriseSettings = async (s: EnterpriseSettings): Promise<EnterpriseSettings> =>
  (
    await API.put<EnterpriseSettings>(`${V1}/enterprise-settings`, {
      ...s.dataRetention,
      ...s.policies,
      ...s.localisation,
      ...s.notificationDefaults,
    })
  ).data;
