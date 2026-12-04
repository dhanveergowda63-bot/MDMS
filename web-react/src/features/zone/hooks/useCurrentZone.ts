import { useCurrentUser } from "../../../shared/auth/auth-context";
import { useApi } from "../../../shared/hooks/useApi";
import { getZone } from "../services/zoneService";

// The zone of the signed-in zone admin (from the session, not from the address or the screen).
export function useZoneId(): string {
  const { zoneId } = useCurrentUser();
  if (!zoneId) throw new Error("Zone pages need a zone admin with a zone.");
  return zoneId;
}

export function useCurrentZone(version = 0) {
  const zoneId = useZoneId();
  const { data } = useApi((signal) => getZone(zoneId, signal), `zone:${zoneId}:${version}`);
  const zone = data?.id === zoneId ? data : undefined;
  return { zoneId, zoneName: zone?.name ?? "…", zone };
}
