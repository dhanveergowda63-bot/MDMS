import assert from "node:assert/strict";
import { test } from "node:test";
import { createReadingPoll, getRefreshJson, PollingAccessError, pollInterval, startPolling } from "../Mdms.Web/wwwroot/js/dashboard-polling.js";

const flush = () => new Promise(resolve => setImmediate(resolve));

function browser() {
    const view = new EventTarget();
    const document = Object.assign(new EventTarget(), { defaultView: view, hidden: false, documentElement: {} });
    const root = { ownerDocument: document, isConnected: true };
    const scheduled = new Map();
    let now = 0;
    let id = 0;
    let mutation;
    view.MutationObserver = class {
        constructor(change) { mutation = change; }
        observe() {}
        disconnect() { mutation = undefined; }
    };
    view.setTimeout = (run, milliseconds) => {
        scheduled.set(++id, { run, at: now + milliseconds });
        return id;
    };
    view.clearTimeout = key => scheduled.delete(key);
    return {
        root, document, view, scheduled,
        async advance(milliseconds) {
            const end = now + milliseconds;
            for (;;) {
                const next = [...scheduled].sort(([, x], [, y]) => x.at - y.at)[0];
                if (!next || next[1].at > end) break;
                const [key, task] = next;
                scheduled.delete(key);
                now = task.at;
                task.run();
                await flush();
            }
            now = end;
        },
        hide(hidden) {
            document.hidden = hidden;
            document.dispatchEvent(new Event("visibilitychange"));
        },
        remove() {
            root.isConnected = false;
            mutation?.();
        }
    };
}

test("uses the rendered snapshot, then waits ten seconds after each completed cycle", async () => {
    const env = browser();
    const states = [];
    const timestamps = [];
    let finish;
    let calls = 0;
    const options = {
        run: () => { calls++; return new Promise(resolve => { finish = resolve; }); },
        state: state => states.push(state),
        synced: time => timestamps.push(time)
    };
    const stop = startPolling(env.root, options);
    assert.equal(startPolling(env.root, options), stop);
    await env.advance(pollInterval - 1);
    assert.equal(calls, 0);
    await env.advance(1);
    assert.equal(calls, 1);
    await env.advance(pollInterval + 1000);
    assert.equal(calls, 1);
    assert.deepEqual(timestamps, []);
    finish("first");
    await flush();
    assert.deepEqual(timestamps, ["first"]);
    await env.advance(pollInterval - 1);
    assert.equal(calls, 1);
    await env.advance(1);
    assert.equal(calls, 2);
    assert.deepEqual(states, ["Live", "Updating", "Live", "Updating"]);
    stop();
    finish("obsolete");
    await flush();
    assert.deepEqual(timestamps, ["first"]);
    assert.equal(env.scheduled.size, 0);
});

test("retries failed and timed-out requests without advancing the last successful sync", async () => {
    const env = browser();
    const states = [];
    const timestamps = [];
    let calls = 0;
    let timeoutSignal;
    const stop = startPolling(env.root, {
        async run(signal) {
            calls++;
            if (calls === 1) return "loaded";
            if (calls === 2) throw new Error("network");
            if (calls === 3) {
                timeoutSignal = signal;
                return new Promise((_, reject) => signal.addEventListener("abort", () => reject(signal.reason), { once: true }));
            }
            return "recovered";
        },
        state: state => states.push(state),
        synced: time => timestamps.push(time)
    });
    await env.advance(2 * pollInterval);
    assert.deepEqual(timestamps, ["loaded"]);
    assert.equal(states.at(-1), "Reconnecting");
    await env.advance(pollInterval);
    await env.advance(14_999);
    assert.equal(timeoutSignal.aborted, false);
    assert.equal(calls, 3);
    await env.advance(1);
    assert.equal(timeoutSignal.aborted, true);
    assert.deepEqual(timestamps, ["loaded"]);
    assert.equal(states.at(-1), "Reconnecting");
    await env.advance(pollInterval);
    assert.deepEqual(timestamps, ["loaded", "recovered"]);
    stop();
});

test("pauses hidden pages, resumes without overlap and discards obsolete responses", async () => {
    const env = browser();
    const updates = [];
    let finish;
    let signal;
    let calls = 0;
    startPolling(env.root, {
        async run(currentSignal, assertCurrent) {
            calls++;
            signal = currentSignal;
            const result = await new Promise(resolve => { finish = resolve; });
            assertCurrent();
            updates.push(result);
            return result;
        },
        state() {},
        synced() {}
    });
    await env.advance(pollInterval);
    env.hide(true);
    assert.equal(signal.aborted, true);
    await env.advance(30_000);
    assert.equal(calls, 1);
    env.hide(false);
    await env.advance(0);
    assert.equal(calls, 1);
    finish("ignored");
    await flush();
    await env.advance(0);
    assert.equal(calls, 2);
    assert.deepEqual(updates, []);
    env.remove();
    assert.equal(signal.aborted, true);
    finish("removed");
    await flush();
    assert.deepEqual(updates, []);
    assert.equal(env.scheduled.size, 0);
});

test("page navigation aborts the request and removes timers", async () => {
    const env = browser();
    const timestamps = [];
    let pending;
    startPolling(env.root, {
        run: signal => {
            pending = signal;
            return new Promise((_, reject) => signal.addEventListener("abort", () => reject(signal.reason), { once: true }));
        },
        state() {},
        synced: value => timestamps.push(value)
    });
    await env.advance(pollInterval);
    env.view.dispatchEvent(new Event("pagehide"));
    await flush();
    assert.equal(pending.aborted, true);
    assert.deepEqual(timestamps, []);
    assert.equal(env.scheduled.size, 0);
});

test("stops on denied access and asks the user to reload through the standard sign-in flow", async () => {
    const env = browser();
    const reports = [];
    startPolling(env.root, {
        run: async () => { throw new PollingAccessError(); },
        state: (...values) => reports.push(values),
        synced: () => assert.fail("A denied request must not update the timestamp")
    });
    await env.advance(pollInterval);
    assert.deepEqual(reports.at(-1), ["Connection paused", true]);
    assert.equal(env.scheduled.size, 0);
    env.hide(true);
    env.hide(false);
    await env.advance(pollInterval);
    assert.equal(env.scheduled.size, 0);
});

test("recognizes authorization errors and redirects without following them", async context => {
    for (const response of [{ status: 401 }, { status: 403 }, { status: 404 }, { type: "opaqueredirect" }]) {
        const mock = context.mock.method(globalThis, "fetch", async (_, config) => {
            assert.equal(config.redirect, "manual");
            assert.equal(config.cache, "no-store");
            assert.equal(config.credentials, "same-origin");
            return response;
        });
        await assert.rejects(getRefreshJson("/zone/dashboard/refresh"), PollingAccessError);
        mock.mock.restore();
    }
});

const time = "2026-12-08T05:30:00.123456+00:00";
const cursor = number => "2026-12-08T05:30:00.12345" + number + "+00:00";
const batch = (number, hasMore, readings = [{ readingId: number }]) => ({
    meterId: 126, readings, nextCursor: cursor(number), hasMore, serverTime: time
});

test("preserves cursor strings and drains at most three sequential pages in one cycle", async () => {
    const used = [], applied = [];
    const pages = [batch(1, true), batch(2, true), batch(3, true), batch(4, false), batch(4, false, [])];
    const poll = createReadingPoll(126, cursor(0), async after => {
        used.push(after);
        return pages.shift();
    }, page => applied.push(...page.readings.map(reading => reading.readingId)));
    assert.equal(await poll(undefined, () => {}), time);
    assert.deepEqual(used, [cursor(0), cursor(1), cursor(2)]);
    assert.equal(await poll(undefined, () => {}), time);
    assert.equal(await poll(undefined, () => {}), time);
    assert.deepEqual(used, [0, 1, 2, 3, 4].map(cursor));
    assert.deepEqual(applied, [1, 2, 3, 4]);
});

test("does not advance after a failure or an unprocessed page", async () => {
    const used = [];
    let requests = 0;
    let accept = false;
    const poll = createReadingPoll(126, cursor(0), async after => {
        used.push(after);
        requests++;
        if (requests === 2) throw new Error("network failure");
        return after === cursor(0) ? batch(1, true) : batch(2, false);
    }, page => {
        if (page.nextCursor === cursor(2) && !accept) throw new Error("not processed");
    });
    await assert.rejects(poll(undefined, () => {}), /network failure/);
    await assert.rejects(poll(undefined, () => {}), /not processed/);
    accept = true;
    await poll(undefined, () => {});
    assert.deepEqual(used, [0, 1, 1, 1].map(cursor));
});

function summaryPage() {
    const elements = new Map();
    function card(key) {
        const classes = new Set(["stat-card"]);
        const value = { textContent: "previous", querySelector: () => null };
        const hint = { textContent: "", hidden: true };
        const element = {
            querySelector: selector => selector === ".stat-card__value" ? value : hint,
            className: "stat-card",
            classList: { contains: name => classes.has(name), toggle: (name, on) => on ? classes.add(name) : classes.delete(name) }
        };
        elements.set(`[data-dashboard-card="${key}"]`, element);
        return { element, value, hint };
    }
    return {
        card, elements,
        querySelector: selector => elements.get(selector) ?? null,
        querySelectorAll: () => []
    };
}

test("applies Enterprise and Zone summaries with explicit zero counts and mapped alert data", async context => {
    const previous = globalThis.document;
    globalThis.document = { querySelectorAll: () => [] };
    context.after(() => { globalThis.document = previous; });
    const { applyEnterprise, applyZone } = await import("../Mdms.Web/wwwroot/js/dashboard-refresh.js");
    const enterprise = summaryPage();
    const critical = enterprise.card("critical");
    const zones = enterprise.card("zones");
    const zoneMap = new EventTarget();
    enterprise.elements.set("[data-zone-map]", zoneMap);
    const zoneEvents = [];
    zoneMap.addEventListener("mdms:zone-rollup", ({ detail }) => zoneEvents.push(detail));
    applyEnterprise(enterprise, {
        totalZones: 4, activeZones: 3, criticalAlerts: 0, unresolvedAlerts: 2, unresolvedCriticalByZone: { 7: 0 }
    }, 20);
    assert.equal(zones.value.textContent, "4");
    assert.equal(zones.hint.textContent, "3 active");
    assert.equal(critical.value.textContent, "0");
    assert.equal(critical.hint.textContent, "2 unresolved across all severities");
    assert.deepEqual(zoneEvents, [{ counts: { 7: 0 }, requestedAt: 20 }]);

    const zone = summaryPage();
    const active = zone.card("active");
    const usage = zone.card("usage");
    const pending = zone.card("pending");
    const zoneCritical = zone.card("critical");
    const meterMap = new EventTarget();
    zone.elements.set("[data-meter-map]", meterMap);
    const meterEvents = [];
    meterMap.addEventListener("mdms:meter-rollup", ({ detail }) => meterEvents.push(detail));
    applyZone(zone, {
        activeMeters: 1, totalMeters: 2, pendingAlerts: 3, criticalAlerts: 1, metersWithCriticalAlerts: 1,
        changePercent: 11, thisMonthAvgKwhPerMeter: 5, baselineAvgKwhPerMeter: 4,
        meterAlerts: { 126: { openCritical: 0, acknowledgedCritical: 1 } }
    }, 30);
    assert.equal(active.hint.textContent, "of 2 meters in the zone");
    assert.equal(usage.value.textContent, "11%");
    assert.ok(usage.element.classList.contains("stat-card--warning"));
    assert.equal(pending.value.textContent, "3");
    assert.equal(zoneCritical.hint.textContent, "1 affected meter");
    assert.equal(meterEvents[0].alerts[126].acknowledgedCritical, 1);
});
