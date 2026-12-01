import { eq, fetchAll } from "../../../services/query";
import type { DemoAccount } from "../../../shared/session/demoAccounts";
import type { User, Zone } from "../../../shared/types/models";

export interface ZoneDemoAccount extends DemoAccount {
  zoneName: string;
}

export async function getZoneDemoAccounts(signal?: AbortSignal): Promise<ZoneDemoAccount[]> {
  const [zones, users] = await Promise.all([
    fetchAll<Zone>("/zones", { sort: { field: "name", direction: "asc" } }, signal),
    fetchAll<User>("/users", { where: { role: eq("zone_admin") } }, signal),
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
