import { useEffect, useRef, useState } from "react";
import { isIdle } from "../auth/idle";
import { loadSession } from "../auth/session";
import { REQUEST_TIMEOUT_MESSAGE } from "../utils/format";
import type { ApiResult } from "./useApi";

export const LIVE_REFRESH_MS = 10_000;

export function pollSequentially(
  run: (signal: AbortSignal) => Promise<void>,
  interval: number,
  visibility: Pick<Document, "visibilityState" | "addEventListener" | "removeEventListener"> | undefined =
    typeof document === "undefined" ? undefined : document,
): () => void {
  let timer: ReturnType<typeof setTimeout> | undefined;
  let pending: AbortController | undefined;
  let disposed = false;
  let resumePending = false;
  const visible = () => visibility?.visibilityState !== "hidden";

  async function poll() {
    if (disposed || pending || !visible()) return;
    const request = new AbortController();
    pending = request;
    const next = Date.now() + interval;
    const timeout = setTimeout(() => request.abort(new Error(REQUEST_TIMEOUT_MESSAGE)), 15_000);
    try {
      await run(request.signal);
    } finally {
      clearTimeout(timeout);
      pending = undefined;
      const delay = resumePending ? 0 : Math.max(0, next - Date.now());
      resumePending = false;
      if (!disposed && visible()) timer = setTimeout(poll, delay);
    }
  }

  function onVisibilityChange() {
    clearTimeout(timer);
    if (!visible()) {
      resumePending = false;
      pending?.abort();
    } else if (pending?.signal.aborted) {
      resumePending = true;
    } else {
      void poll();
    }
  }

  visibility?.addEventListener("visibilitychange", onVisibilityChange);
  void poll();
  return () => {
    disposed = true;
    visibility?.removeEventListener("visibilitychange", onVisibilityChange);
    clearTimeout(timer);
    pending?.abort();
  };
}

export function usePollingApi<T>(
  fetcher: (signal: AbortSignal, previous: T | undefined) => Promise<T>,
  key: string | null,
  revision = 0,
): ApiResult<T> {
  const latestFetcher = useRef(fetcher);
  useEffect(() => {
    latestFetcher.current = fetcher;
  }, [fetcher]);

  const [state, setState] = useState<{ key: string; data?: T; error?: unknown }>();
  useEffect(() => {
    if (key === null) return;
    let previous: T | undefined;
    let active = true;
    const stop = pollSequentially(async (signal) => {
      try {
        // A visibility event can resume polling before the auth provider handles idle logout.
        const session = loadSession();
        if (session && isIdle(session.idleTimeoutMinutes * 60_000)) return;
        const data = await latestFetcher.current(signal, previous);
        if (!active || signal.aborted) return;
        previous = data;
        setState((last) => last?.key === key && !last.error && Object.is(last.data, data) ? last : { key, data });
      } catch (error) {
        const timedOut = signal.reason?.message === REQUEST_TIMEOUT_MESSAGE;
        if (active && (!signal.aborted || timedOut)) {
          setState((last) => ({
            key, data: last?.key === key ? last.data : undefined, error: timedOut ? signal.reason : error,
          }));
        }
      }
    }, LIVE_REFRESH_MS);
    return () => {
      active = false;
      stop();
    };
  }, [key, revision]);

  return {
    data: state?.key === key ? state?.data : undefined,
    error: state?.key === key ? state?.error : undefined,
    loading: key !== null && state?.key !== key,
  };
}
