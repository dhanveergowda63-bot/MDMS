import { useEffect, useState } from "react";
import { getJson } from "../../services/api";
import { configureFormatting } from "../utils/format";
import { applyDefaultLanguage } from "../i18n/i18n";

interface LocalisationDto {
  localisation: { timeZone: string; currency: string; defaultLanguage?: string };
}

// Loaded once per page load; every signed-in role may read the Enterprise settings.
let loaded = false;
let pending: Promise<void> | null = null;

function loadLocalisation(): Promise<void> {
  pending ??= getJson<LocalisationDto>("/enterprise-settings")
    .then((s) => {
      configureFormatting(s.localisation);
      // The Enterprise default language, until the user picks one in the header.
      applyDefaultLanguage(s.localisation.defaultLanguage);
      loaded = true;
    })
    .catch(() => {
      // The defaults (Asia/Kolkata, INR) stay in use; the next page load tries again.
      pending = null;
    });
  return pending;
}

/**
 * Applies the Enterprise time zone and currency to the shared format helpers
 * (shared/utils/format.ts). Returns false until they are applied, so pages do not
 * render once with the defaults and then change.
 */
export function useLocalisation(): boolean {
  const [ready, setReady] = useState(loaded);

  useEffect(() => {
    if (ready) return;
    let active = true;
    loadLocalisation().finally(() => {
      if (active) setReady(true);
    });
    return () => {
      active = false;
    };
  }, [ready]);

  return ready;
}
