import { useSyncExternalStore } from "react";

let revision = 0;
const listeners = new Set<() => void>();

export function refreshZones() {
  revision++;
  listeners.forEach((listener) => listener());
}

function subscribe(listener: () => void) {
  listeners.add(listener);
  return () => { listeners.delete(listener); };
}

const getSnapshot = () => revision;

export const useZoneRevision = () => useSyncExternalStore(subscribe, getSnapshot);
