import { useEffect } from "react";
import type { ComponentType } from "react";

export type PageLoader = () => Promise<{ default: ComponentType }>;

// After sign-in, fetches the pages of the user's area while the browser is idle,
// so moving between them does not wait for a download. Skipped with Data Saver on.
export default function PreloadPages({ pages }: { pages: PageLoader[] }) {
  useEffect(() => {
    const connection = (navigator as Navigator & { connection?: { saveData?: boolean } }).connection;
    if (connection?.saveData) return;
    const run = () => {
      for (const load of pages) {
        load().catch(() => undefined); // a failed preload just loads again on navigation
      }
    };
    if (typeof window.requestIdleCallback === "function") {
      const id = window.requestIdleCallback(run, { timeout: 3000 });
      return () => window.cancelIdleCallback(id);
    }
    const id = window.setTimeout(run, 1500);
    return () => window.clearTimeout(id);
  }, [pages]);
  return null;
}
