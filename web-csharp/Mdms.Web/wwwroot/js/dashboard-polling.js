export const pollInterval = 10_000;
export const readingPagesPerPoll = 3;
const requestTimeout = 15_000;
const pollers = new WeakMap();

export class PollingAccessError extends Error {}

export function startPolling(root, { run, state, synced, initialState = "Live" }) {
    if (pollers.has(root)) return pollers.get(root);
    const document = root.ownerDocument;
    const view = document.defaultView;
    let timer;
    let pending;
    let paused = document.hidden;
    let resumePending = false;
    let disposed = false;

    function schedule(delay) {
        view.clearTimeout(timer);
        if (!disposed && !paused && !pending && root.isConnected)
            timer = view.setTimeout(poll, delay);
    }

    async function poll() {
        if (disposed || paused || pending || !root.isConnected) return;
        const request = new AbortController();
        pending = request;
        const timeout = view.setTimeout(() => request.abort(), requestTimeout);
        const assertCurrent = () => {
            request.signal.throwIfAborted();
            if (disposed || paused || !root.isConnected) throw new DOMException("Polling paused", "AbortError");
        };
        state("Updating");
        try {
            const serverTime = await run(request.signal, assertCurrent);
            assertCurrent();
            synced(serverTime);
            state("Live");
        } catch (error) {
            if (!disposed && !paused && root.isConnected) {
                if (error instanceof PollingAccessError) {
                    stop();
                    state("Connection paused", true);
                } else if (!resumePending) {
                    state("Reconnecting");
                }
            }
        } finally {
            view.clearTimeout(timeout);
            pending = undefined;
            const delay = resumePending ? 0 : pollInterval;
            resumePending = false;
            schedule(delay);
        }
    }

    function pause() {
        paused = true;
        resumePending = false;
        view.clearTimeout(timer);
        pending?.abort();
        state("Paused");
    }

    function resume() {
        if (disposed || document.hidden || !paused) return;
        paused = false;
        if (pending) resumePending = true;
        else schedule(0);
    }

    function visibilityChanged() {
        if (document.hidden) pause();
        else resume();
    }

    function pageHidden(event) {
        if (event.persisted) pause();
        else stop();
    }

    function pageShown(event) {
        if (event.persisted) resume();
    }

    function stop() {
        if (disposed) return;
        disposed = true;
        view.clearTimeout(timer);
        pending?.abort();
        observer.disconnect();
        document.removeEventListener("visibilitychange", visibilityChanged);
        view.removeEventListener("pagehide", pageHidden);
        view.removeEventListener("pageshow", pageShown);
        pollers.delete(root);
    }

    const observer = new view.MutationObserver(() => {
        if (!root.isConnected) stop();
    });
    observer.observe(document.documentElement, { childList: true, subtree: true });
    document.addEventListener("visibilitychange", visibilityChanged);
    view.addEventListener("pagehide", pageHidden);
    view.addEventListener("pageshow", pageShown);

    pollers.set(root, stop);
    state(paused ? "Paused" : initialState);
    schedule(pollInterval);
    return stop;
}

export async function getRefreshJson(url, signal) {
    const response = await fetch(url, {
        credentials: "same-origin", redirect: "manual", cache: "no-store", headers: { Accept: "application/json" }, signal
    });
    if (response.type === "opaqueredirect" || [401, 403, 404].includes(response.status))
        throw new PollingAccessError("Dashboard access is unavailable.");
    if (!response.ok) throw new Error("Dashboard refresh failed.");
    return response.json();
}

export function createReadingPoll(meterId, seedCursor, load, apply) {
    let cursor = seedCursor || null;
    return async (signal, assertCurrent) => {
        let page;
        for (let index = 0; index < readingPagesPerPoll; index++) {
            page = await load(cursor, signal);
            assertCurrent();
            if (page.meterId !== meterId || !Array.isArray(page.readings) || typeof page.hasMore !== "boolean" ||
                (page.nextCursor !== null && typeof page.nextCursor !== "string") ||
                (page.hasMore && page.readings.length === 0) ||
                (page.readings.length > 0 && (!page.nextCursor || page.nextCursor === cursor)) ||
                typeof page.serverTime !== "string" || !Number.isFinite(Date.parse(page.serverTime))) {
                throw new Error("Invalid incremental readings response.");
            }

            apply(page);
            cursor = page.nextCursor ?? cursor;
            if (!page.hasMore) break;
        }
        return page.serverTime;
    };
}
