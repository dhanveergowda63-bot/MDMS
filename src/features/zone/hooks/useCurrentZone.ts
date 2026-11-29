import { useApi } from "../../../shared/hooks/useApi";
import { getCurrentZoneId } from "../constants";
import { getZone } from "../services/zoneService";

export function useCurrentZone() {
  const zoneId = getCurrentZoneId();
  const { data } = useApi((signal) => getZone(zoneId, signal), `zone:${zoneId}`);
  return { zoneId, zoneName: data?.name ?? "…", zone: data };
}
