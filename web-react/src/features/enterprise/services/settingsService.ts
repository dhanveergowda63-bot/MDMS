import { getJson } from "../../../services/api";
import type { EnterpriseSettings } from "../types/enterprise";

export const getEnterpriseSettings = () => getJson<EnterpriseSettings>("/enterprise-settings");
