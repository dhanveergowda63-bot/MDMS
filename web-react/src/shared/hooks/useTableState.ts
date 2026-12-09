import { useMemo, useState } from "react";
import { useSearchParams } from "react-router-dom";
import type { SortState } from "../types/api";
import { useDebouncedValue } from "./useDebouncedValue";

interface TableStateOptions<F> {
  sort: SortState;
  filters: F;
  pageSize?: number;
  // Prefix for the URL parameters when one page has more than one table (e.g. "meters.").
  urlPrefix?: string;
}

// "-name" <-> { field: "name", direction: "desc" }
const sortToText = (s: SortState) => `${s.direction === "desc" ? "-" : ""}${s.field}`;
const textToSort = (text: string): SortState =>
  text.startsWith("-") ? { field: text.slice(1), direction: "desc" } : { field: text, direction: "asc" };

/**
 * Page, sort, search and filter state for a server-driven DataTable, kept in the address
 * (?page=2&sort=-name&q=abc&status=Active) so a reload, a shared link or Back keeps the view.
 * Default values are left out of the address. Changing sort, search or a filter goes back to page 1.
 */
export function useTableState<F extends Record<string, string>>({
  sort: initialSort,
  filters: initialFilters,
  pageSize = 10,
  urlPrefix = "",
}: TableStateOptions<F>) {
  const [params, setParams] = useSearchParams();
  const name = (key: string) => `${urlPrefix}${key}`;

  const page = Math.max(1, Math.floor(Number(params.get(name("page")))) || 1);
  const sortText = params.get(name("sort"));
  const sort = useMemo(() => (sortText ? textToSort(sortText) : initialSort), [sortText, initialSort]);

  // A filter set back to its default is removed from the address; "" (All) can differ from the default.
  const filterText = Object.keys(initialFilters)
    .map((k) => `${k}=${params.get(name(k)) ?? ""}`)
    .join("&");
  const filters = useMemo(() => {
    const out: Record<string, string> = {};
    for (const k of Object.keys(initialFilters)) out[k] = params.get(name(k)) ?? initialFilters[k];
    return out as F;
    // filterText captures every filter value read here
    // eslint-disable-next-line react-hooks/exhaustive-deps
  }, [filterText]);

  // The search box keeps its own state while typing; the address follows it.
  const [search, setSearchState] = useState(() => params.get(name("q")) ?? "");
  const debouncedSearch = useDebouncedValue(search);

  // Writes the changes into the address without adding a history entry per keystroke.
  const update = (changes: Record<string, string | null>, resetPage: boolean) =>
    setParams(
      (prev) => {
        const next = new URLSearchParams(prev);
        for (const [key, value] of Object.entries(changes)) {
          if (value === null) next.delete(name(key));
          else next.set(name(key), value);
        }
        if (resetPage) next.delete(name("page"));
        return next;
      },
      { replace: true },
    );

  return {
    page,
    setPage: (next: number) => update({ page: next > 1 ? String(next) : null }, false),
    pageSize,
    sort,
    setSort: (next: SortState) =>
      update({ sort: sortToText(next) === sortToText(initialSort) ? null : sortToText(next) }, true),
    search,
    debouncedSearch,
    setSearch: (value: string) => {
      setSearchState(value);
      update({ q: value.trim() ? value : null }, true);
    },
    filters,
    setFilters: (values: Partial<F>) => update(
      Object.fromEntries(Object.entries(values).map(([key, value]) => [key, value === initialFilters[key] ? null : value])),
      true,
    ),
    setFilter: <K extends keyof F>(key: K, value: F[K]) =>
      update({ [key as string]: value === initialFilters[key] ? null : value }, true),
  };
}
