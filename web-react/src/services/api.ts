import { isAxiosError } from "axios";
import API from "./http";
import type { Paginated, SortState } from "../shared/types/api";

// Helpers for the C# API (/api/v1). Lists come back as PagedResult and are
// turned into the Paginated shape the pages already use.

export const V1 = "/api/v1";

export interface PagedResult<T> {
  items: T[];
  page: number;
  pageSize: number;
  totalCount: number;
}

type ParamValue = string | number | boolean | null | undefined;
export type Params = Record<string, ParamValue>;

// The API rejects empty strings for filters, so "" / null / undefined ("All") are dropped.
const clean = (params: Params = {}) =>
  Object.fromEntries(
    Object.entries(params).filter(([, v]) => v !== undefined && v !== null && v !== ""),
  ) as Record<string, string | number | boolean>;

export async function getJson<T>(path: string, params?: Params, signal?: AbortSignal): Promise<T> {
  const res = await API.get<T>(`${V1}${path}`, { params: clean(params), signal });
  return res.data;
}

// Saves with PUT and returns what the API saved.
export async function putJson<T>(path: string, body: unknown): Promise<T> {
  const res = await API.put<T>(`${V1}${path}`, body);
  return res.data;
}

// A 400 from a save lists the bad fields ({ errors: { HighConsumptionKwh: ["..."] } }).
// Returns them as { highConsumptionKwh: "..." } so forms can show each under its field,
// or null when the error is something else.
export function apiFieldErrors(error: unknown): Record<string, string> | null {
  if (!isAxiosError(error) || error.response?.status !== 400) return null;
  const errors = (error.response.data as { errors?: Record<string, string[]> } | undefined)?.errors ?? {};
  return Object.fromEntries(
    Object.entries(errors).map(([key, messages]) => {
      const field = key.replace(/^\$\./, "");
      return [field.charAt(0).toLowerCase() + field.slice(1), messages[0] ?? "Invalid value"];
    }),
  );
}

// 409 from a save: the change clashes with existing data (e.g. an email already in use).
export const isConflict = (error: unknown): boolean => isAxiosError(error) && error.response?.status === 409;

export function toPaginated<D, T>(page: PagedResult<D>, map: (d: D) => T): Paginated<T> {
  const pages = Math.max(1, Math.ceil(page.totalCount / page.pageSize));
  return {
    first: 1,
    prev: page.page > 1 ? page.page - 1 : null,
    next: page.page < pages ? page.page + 1 : null,
    last: pages,
    pages,
    items: page.totalCount,
    data: page.items.map(map),
  };
}

export async function getPage<D, T>(
  path: string,
  params: Params,
  map: (d: D) => T,
  signal?: AbortSignal,
): Promise<Paginated<T>> {
  return toPaginated(await getJson<PagedResult<D>>(path, params, signal), map);
}

// Every row of a list (100 per request). Lists here are small (tens to a few hundred rows).
export async function getAll<D>(path: string, params: Params, signal?: AbortSignal): Promise<D[]> {
  const rows: D[] = [];
  for (let page = 1; ; page++) {
    const res = await getJson<PagedResult<D>>(path, { ...params, page, pageSize: 100 }, signal);
    rows.push(...res.items);
    if (rows.length >= res.totalCount || res.items.length === 0) return rows;
  }
}

export async function getCount(path: string, params: Params, signal?: AbortSignal): Promise<number> {
  const res = await getJson<PagedResult<unknown>>(path, { ...params, page: 1, pageSize: 1 }, signal);
  return res.totalCount;
}

// Maps a table sort to the API's sort value; sorts the endpoint does not support are dropped
// (the API then uses its default order).
// React column key -> API sort field, for both directions: { id: "meterNumber" } gives
// { id: "meterNumber", "-id": "-meterNumber" }.
export const sortFields = (fields: Record<string, string>): Record<string, string> =>
  Object.fromEntries(Object.entries(fields).flatMap(([col, api]) => [[col, api], [`-${col}`, `-${api}`]]));

export function toSort(sort: SortState | undefined, supported: Record<string, string>): string | undefined {
  if (!sort) return undefined;
  return supported[`${sort.direction === "desc" ? "-" : ""}${sort.field}`];
}

// ---- dates ----

const IST_OFFSET_MS = 330 * 60_000;
const DAY_MS = 86_400_000;

// Calendar day in India time of an ISO timestamp, "YYYY-MM-DD".
export const istDate = (iso: string) => new Date(Date.parse(iso) + IST_OFFSET_MS).toISOString().slice(0, 10);

export const shiftDate = (isoDate: string, days: number) =>
  new Date(Date.parse(`${isoDate}T00:00:00Z`) + days * DAY_MS).toISOString().slice(0, 10);

// The API allows at most 367 days per range request, so longer ranges are split.
export async function getInChunks<T>(
  from: string,
  to: string,
  load: (from: string, to: string) => Promise<T[]>,
): Promise<T[]> {
  const rows: T[] = [];
  for (let start = from; start <= to; start = shiftDate(start, 366)) {
    const end = shiftDate(start, 365) < to ? shiftDate(start, 365) : to;
    rows.push(...(await load(start, end)));
  }
  return rows;
}
