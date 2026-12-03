import { getAll } from "../../../services/api";
import { mapUser, mapZone } from "../../../services/mdms";
import type { UserDto, ZoneDto } from "../../../services/mdms";
import type { DemoAccount } from "../../../shared/session/demoAccounts";

export interface ZoneDemoAccount extends DemoAccount {
  zoneName: string;
}

export async function getZoneDemoAccounts(signal?: AbortSignal): Promise<ZoneDemoAccount[]> {
  const [zones, users] = await Promise.all([
    getAll<ZoneDto>("/zones", { sort: "name" }, signal).then((rows) => rows.map(mapZone)),
    getAll<UserDto>("/users", { role: "zone_admin" }, signal).then((rows) => rows.map(mapUser)),
  ]);

  return zones.map((zone) => {
    const admin = users.find((user) => user.id === zone.adminId);
    if (!admin || admin.zoneId !== zone.id) {
      throw new Error(`Zone "${zone.name}" has an invalid zone-admin assignment.`);
    }
    return {
      userId: admin.id,
      name: admin.name,
      email: admin.email,
      zoneId: zone.id,
      zoneName: zone.name,
    };
  });
}
