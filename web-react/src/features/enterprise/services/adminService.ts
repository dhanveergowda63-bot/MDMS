import { getAll } from "../../../services/api";
import { mapUser } from "../../../services/mdms";
import type { UserDto } from "../../../services/mdms";
import type { User } from "../../../shared/types/models";

export const getZoneAdmins = async (signal?: AbortSignal): Promise<User[]> =>
  (await getAll<UserDto>("/users", { role: "zone_admin", sort: "name" }, signal)).map(mapUser);
