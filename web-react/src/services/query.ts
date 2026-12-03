import type { SortState } from "../shared/types/api";

// Typed list query kept from the JSON Server version; ZoneManagementPage still builds one
// and enterprise/services/zoneService.ts turns it into API params. Requests go through api.ts.

type Operator =
  | "eq"
  | "ne"
  | "lt"
  | "lte"
  | "gt"
  | "gte"
  | "in"
  | "contains"
  | "startsWith"
  | "endsWith";
type Scalar = string | number | boolean;
export type Condition = Partial<Record<Operator, Scalar | Scalar[]>>;

export interface ListQuery {
  page?: number;
  perPage?: number;
  sort?: SortState | SortState[];
  // Field -> condition. Undefined conditions are skipped (e.g. "All" filters).
  where?: Record<string, Condition | undefined>;
  // Case-insensitive "contains" search over several fields (OR).
  search?: { term: string; fields: string[] };
}

// Equality condition that is skipped for empty values ("" means "All").
export const eq = (value: Scalar | undefined | null): Condition | undefined =>
  value === undefined || value === null || value === "" ? undefined : { eq: value };
