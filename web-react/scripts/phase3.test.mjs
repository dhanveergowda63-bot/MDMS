import assert from "node:assert/strict";
import { readFile } from "node:fs/promises";
import { after, test } from "node:test";
import { createServer } from "vite";
import { createMeterBuckets } from "../../web-csharp/Mdms.Web/wwwroot/js/live-charts.js";

const vite = await createServer({
  configFile: false,
  optimizeDeps: { noDiscovery: true, include: [] },
  server: { middlewareMode: true, ws: false },
});
after(() => vite.close());

const [live, mdms, http, polling, enterprise, zone, alerts, inbox, format, meterData] = await Promise.all([
  vite.ssrLoadModule("/src/shared/components/meters/liveMeter.ts"),
  vite.ssrLoadModule("/src/services/mdms.ts"),
  vite.ssrLoadModule("/src/services/http.ts"),
  vite.ssrLoadModule("/src/shared/hooks/usePollingApi.ts"),
  vite.ssrLoadModule("/src/features/enterprise/services/dashboardService.ts"),
  vite.ssrLoadModule("/src/features/zone/services/dashboardService.ts"),
  vite.ssrLoadModule("/src/features/zone/services/alertService.ts"),
  vite.ssrLoadModule("/src/features/end-user/services/notificationService.ts"),
  vite.ssrLoadModule("/src/shared/utils/format.ts"),
  vite.ssrLoadModule("/src/features/end-user/services/meterDataService.ts"),
]);

const cutoff = "2026-12-08T18:29:59.123456+00:00";
const beforeMidnight = { readingId: 21, readAt: cutoff, registerKwh: 200, consumptionKwh: 2 };
const nextMicrosecond = {
  readingId: 22, readAt: "2026-12-08T18:29:59.123457Z", registerKwh: 200.125, consumptionKwh: 0.125,
};
const afterMidnight = {
  readingId: 23, readAt: "2026-12-09T00:00:00.000001+05:30", registerKwh: 201.125, consumptionKwh: 1,
};
const meter = mdms.mapMeter({ id: 9, meterNumber: "M-1009", zoneId: 2, lastReadingAt: cutoff });
const page = (readings, hasMore = false) => ({
  meterId: 9, readings, hasMore, nextCursor: readings.at(-1)?.readAt ?? null, serverTime: "2026-12-09T00:01:00Z",
});
const empty = () => ({
  cursor: cutoff, anchor: "2026-12-08", latest: beforeMidnight, hourly: new Map(), daily: new Map(),
});

function mockApi(t, handler) {
  const api = http.default;
  const original = api.defaults.adapter;
  const calls = [];
  api.defaults.adapter = async (config) => {
    calls.push(config);
    return { data: handler(config), status: 200, statusText: "OK", headers: {}, config };
  };
  t.after(() => { api.defaults.adapter = original; });
  return calls;
}

test("React and MVC produce the same IST hourly totals from the same incremental DTOs", () => {
  const readings = [beforeMidnight, nextMicrosecond, nextMicrosecond, afterMidnight];
  for (const pinned of [false, true]) {
    const values = Array(24).fill(0);
    values[23] = 2;
    const mvc = createMeterBuckets({ range: "day", anchor: "2026-12-08", cursor: cutoff, pinned, values, hasReadings: true });
    let expected;
    mvc(readings, (chart) => { expected = chart.values; });
    const selection = { range: "day", date: pinned ? "2026-12-08" : undefined };
    const snapshot = live.applyMeterPage({ ...empty(), hourly: new Map([[23, 2]]) }, page(readings), meter, selection);
    assert.deepEqual(live.meterChart(snapshot, "day").points.map(({ kwh }) => kwh), expected);
    assert.equal(snapshot.anchor, pinned ? "2026-12-08" : "2026-12-09");
    assert.equal(snapshot.latest.registerKwh, 201.125);
    assert.equal(snapshot.latest.readAt, afterMidnight.readAt);
  }
});

test("daily buckets preserve the IST week, month and year boundaries and the pinned analysis range", () => {
  const reading = (readAt, consumptionKwh) => ({ readAt, registerKwh: 200, consumptionKwh });
  const readings = [reading("2026-12-25T18:30:00Z", 1), reading("2026-12-31T18:29:59Z", 2),
    reading("2026-12-31T18:30:00Z", 4), reading("2027-01-01T18:30:00Z", 8)];
  for (const [range, expected] of [
    ["week", [1, 0, 0, 0, 0, 2, 4]],
    ["month", [4, 0, 0, 0, 0]],
    ["year", [0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 3, 4]],
  ]) {
    const selection = { range, date: "2027-01-01", analysis: { from: "2026-12-30", to: "2027-01-01" } };
    const snapshot = live.applyMeterPage({ ...empty(), anchor: selection.date }, page(readings), meter, selection);
    assert.deepEqual(live.meterChart(snapshot, range).points.map(({ kwh }) => kwh), expected);
    assert.equal(snapshot.daily.has("2027-01-02"), false);
    assert.equal(snapshot.cursor, readings.at(-1).readAt);
  }
});

test("meter loading uses the MVC readings endpoints and drains pages using exact cursors", async (t) => {
  const calls = mockApi(t, ({ url, params }) => {
    if (url.endsWith("/hourly")) return [{ hour: 23, readingKwh: 200, consumptionKwh: 2 }];
    if (!params.cursor) return page([beforeMidnight]);
    if (params.cursor === cutoff) return page([nextMicrosecond], true);
    assert.equal(params.cursor, nextMicrosecond.readAt);
    return page([afterMidnight]);
  });
  const { signal } = new AbortController();
  const selection = { range: "day" };
  const snapshot = await live.refreshLiveMeter(meter, selection, signal);
  const next = await live.refreshLiveMeter(meter, selection, signal, snapshot);
  assert.deepEqual(calls.map(({ url, params }) => [url, params]), [
    ["/api/v1/meters/9/readings/latest", { limit: 1 }],
    ["/api/v1/meters/9/readings/hourly", { date: "2026-12-08", through: cutoff, aggregate: true }],
    ["/api/v1/meters/9/readings/latest", { cursor: cutoff, limit: 100 }],
    ["/api/v1/meters/9/readings/latest", { cursor: nextMicrosecond.readAt, limit: 100 }],
  ]);
  assert.ok(calls.every((request) => request.signal === signal));
  assert.equal(next.hourly.get(0), 1);
  assert.equal(next.syncedAt, page([]).serverTime);
  const mvc = await readFile(new URL("../../web-csharp/Mdms.Web/Services/ApiClient/MetersApiClient.cs", import.meta.url), "utf8");
  assert.match(mvc, /api\/v1\/meters\/\{id\}\/readings\/latest/);
  assert.match(mvc, /api\/v1\/meters\/\{id\}\/readings\/hourly/);
});

test("an empty meter starts from the minimum cursor and later plots its first reading", async (t) => {
  const calls = mockApi(t, ({ params }) => params.cursor ? page([beforeMidnight]) : page([]));
  const selection = { range: "day" };
  const { signal } = new AbortController();
  const seed = await live.refreshLiveMeter(meter, selection, signal);
  const next = await live.refreshLiveMeter(meter, selection, signal, seed);
  assert.equal(calls[1].params.cursor, "0001-01-01T00:00:00Z");
  assert.equal(next.anchor, "2026-12-08");
  assert.equal(next.hourly.get(23), 2);
});

test("daily snapshots use the same cutoff and update customer analysis without reloading history", async (t) => {
  const calls = mockApi(t, ({ url, params }) => {
    if (!url.endsWith("/latest")) return [{ date: "2026-12-08", readingKwh: 200, consumptionKwh: 2 }];
    return params.cursor ? page([nextMicrosecond, afterMidnight]) : page([beforeMidnight]);
  });
  const { signal } = new AbortController();
  const selection = { range: "week", date: "2026-12-08", analysis: { from: "2026-12-05", to: "2026-12-08" } };
  const seed = await live.refreshLiveMeter(meter, selection, signal);
  const next = await live.refreshLiveMeter(meter, selection, signal, seed);
  assert.deepEqual(calls.map(({ url, params }) => [url, params]), [
    ["/api/v1/meters/9/readings/latest", { limit: 1 }],
    ["/api/v1/meters/9/readings", { from: "2026-12-01", to: "2026-12-08", through: cutoff }],
    ["/api/v1/meters/9/readings/latest", { cursor: cutoff, limit: 100 }],
  ]);
  assert.equal(next.anchor, "2026-12-08");
  assert.equal(next.daily.get("2026-12-08").readingKwh, 200.125);
  assert.equal(next.daily.get("2026-12-08").consumptionKwh, 2.125);
  assert.equal(next.daily.has("2026-12-09"), false);
  assert.equal(next.latest.registerKwh, 201.125);
  const mvc = await readFile(new URL("../../web-csharp/Mdms.Web/Services/ApiClient/MetersApiClient.cs", import.meta.url), "utf8");
  assert.match(mvc, /api\/v1\/meters\/\{id\}\/readings", new QueryParams\(\)\.Add\("from", from\)\.Add\("to", to\)\s*\.Add\("through",/);
});

test("polls never overlap and disposal aborts the in-flight request", async (t) => {
  t.mock.timers.enable({ apis: ["Date", "setTimeout"], now: 0 });
  const requests = [];
  const stop = polling.pollSequentially((signal) => new Promise((resolve) => requests.push({ signal, resolve })), 10_000);
  t.mock.timers.tick(25_000);
  assert.equal(requests.length, 1);
  requests[0].resolve();
  await Promise.resolve();
  t.mock.timers.tick(0);
  assert.equal(requests.length, 2);
  stop();
  assert.equal(requests[1].signal.aborted, true);
  requests[1].resolve();
  await Promise.resolve();
  t.mock.timers.tick(25_000);
  assert.equal(requests.length, 2);
});

test("a hidden tab stops requests and resumes once the cancelled request settles", async (t) => {
  t.mock.timers.enable({ apis: ["Date", "setTimeout"], now: 0 });
  const visibility = Object.assign(new EventTarget(), { visibilityState: "hidden" });
  const requests = [];
  const stop = polling.pollSequentially((signal) => new Promise((resolve) => requests.push({ signal, resolve })), 10_000, visibility);
  const setVisibility = (visibilityState) => {
    visibility.visibilityState = visibilityState;
    visibility.dispatchEvent(new Event("visibilitychange"));
  };
  t.mock.timers.tick(20_000);
  assert.equal(requests.length, 0);
  setVisibility("visible");
  assert.equal(requests.length, 1);
  setVisibility("hidden");
  assert.equal(requests[0].signal.aborted, true);
  setVisibility("visible");
  assert.equal(requests.length, 1);
  requests[0].resolve();
  await Promise.resolve();
  t.mock.timers.tick(0);
  assert.equal(requests.length, 2);
  requests[1].resolve();
  await Promise.resolve();
  setVisibility("hidden");
  t.mock.timers.tick(20_000);
  assert.equal(requests.length, 2);
  stop();
  setVisibility("visible");
  assert.equal(requests.length, 2);
});

test("a timeout cancels a stalled refresh and polling retries", async (t) => {
  t.mock.timers.enable({ apis: ["Date", "setTimeout"], now: 0 });
  const signals = [];
  const stop = polling.pollSequentially((signal) => new Promise((resolve) => {
    signals.push(signal);
    signal.addEventListener("abort", resolve, { once: true });
  }), 10_000);
  t.mock.timers.tick(15_000);
  assert.equal(signals[0].reason.message, format.REQUEST_TIMEOUT_MESSAGE);
  await Promise.resolve();
  t.mock.timers.tick(0);
  assert.equal(signals.length, 2);
  assert.equal(signals[1].aborted, false);
  stop();
});

test("a pinned chart and rolling archive only request and keep their own date windows", async (t) => {
  const pinned = { date: "2025-01-03", readingKwh: 101, consumptionKwh: 1 };
  const current = { date: "2026-12-08", readingKwh: 200, consumptionKwh: 2 };
  const calls = mockApi(t, ({ url, params }) => {
    if (url.endsWith("/latest")) return page([beforeMidnight]);
    return params.to === pinned.date ? [pinned] : [current];
  });
  const selection = { range: "week", date: pinned.date, analysis: null };
  const seed = await live.refreshLiveMeter(meter, selection, new AbortController().signal);
  assert.deepEqual(calls.slice(1).map(({ params }) => [params.from, params.to]), [
    ["2024-12-28", "2025-01-03"], ["2026-10-10", "2026-12-08"],
  ]);

  let snapshot = seed;
  for (let day = 0; day < 400; day++) {
    const reading = {
      readAt: new Date(Date.UTC(2026, 11, 9 + day)).toISOString(),
      registerKwh: 201 + day,
      consumptionKwh: 1,
    };
    snapshot = live.applyMeterPage(snapshot, page([reading]), meter, selection);
  }
  assert.equal(snapshot.anchor, pinned.date);
  assert.equal(snapshot.daily.get(pinned.date).consumptionKwh, 1);
  assert.equal(snapshot.daily.size, 61);
  assert.equal(snapshot.daily.has(current.date), false);
  assert.equal(snapshot.latest.registerKwh, 600);
});

test("reading catch-up is bounded and resumes from the backend cursor on the next refresh", async (t) => {
  const readings = Array.from({ length: 4 }, (_, index) => ({
    readAt: `2026-12-09T00:01:0${index}.123456+00:00`,
    registerKwh: 201 + index,
    consumptionKwh: 1,
  }));
  let failOnSecondPage = true;
  const calls = mockApi(t, ({ params }) => {
    const index = readings.findIndex((reading) => reading.readAt === params.cursor) + 1;
    if (index === 1 && failOnSecondPage) throw Error("Temporary network failure");
    return page([readings[index]], index < readings.length - 1);
  });
  const selection = { range: "week" };
  const seed = { ...empty(), syncedAt: "2026-12-08T18:29:59Z" };
  const { signal } = new AbortController();
  await assert.rejects(live.refreshLiveMeter(meter, selection, signal, seed), /Temporary network failure/);
  assert.equal(seed.daily.size, 0);
  assert.equal(seed.cursor, cutoff);
  assert.equal(seed.syncedAt, "2026-12-08T18:29:59Z");
  failOnSecondPage = false;
  const next = await live.refreshLiveMeter(meter, selection, signal, seed);
  assert.equal(calls.length, 5);
  assert.equal(next.cursor, readings[2].readAt);
  assert.equal(next.daily.get("2026-12-09").consumptionKwh, 3);
  const final = await live.refreshLiveMeter(meter, selection, signal, next);
  assert.equal(calls[5].params.cursor, readings[2].readAt);
  assert.equal(final.daily.get("2026-12-09").consumptionKwh, 4);
  assert.equal(final.daily.get("2026-12-09").readingKwh, 204);
});

test("live timestamps distinguish successful responses in the same minute", () => {
  const first = "2026-12-09T00:01:03Z";
  const second = "2026-12-09T00:01:13Z";
  assert.equal(format.formatDateTime(first), format.formatDateTime(second));
  assert.notEqual(format.formatDateTime(first, true), format.formatDateTime(second, true));
});

test("dashboard counts, chart values and map previews come from the shared summaries", async (t) => {
  const calls = mockApi(t, ({ url }) => url.endsWith("/enterprise") ? {
    criticalAlerts: 2, unresolvedCriticalByZone: { 2: 2 }, recentCriticalAlerts: [],
    averageDailyByZone: [{ zoneId: 2, zoneName: "South", avgDailyKwh: 19.9 }],
  } : {
    pendingAlerts: 3, criticalAlerts: 2, history: [],
    meterAlerts: [{ meterId: 9, openCritical: 1, acknowledgedCritical: 1, warnings: 1, latestAlert: { type: "Low consumption" } }],
  });
  const { signal } = new AbortController();
  const org = await enterprise.getEnterpriseDashboard(signal);
  const district = await zone.getZoneDashboard("2", signal);
  assert.equal(org.criticalByZone.get("2"), 2);
  assert.equal(org.chart[0].kwh, 19.9);
  assert.equal(district.pendingAlerts, 3);
  assert.equal(district.alertsByMeter.get(9).acknowledgedCritical, 1);
  assert.equal(district.alertsByMeter.get(9).latest.type, "Low consumption");
  assert.deepEqual(calls.map(({ url }) => url), ["/api/v1/dashboards/enterprise", "/api/v1/dashboards/zone/2"]);
});

test("alert filters and transitions use the existing API and keep lifecycle fields", async (t) => {
  const dto = { id: 25, meterId: 9, meterNumber: meter.id, type: "Low consumption", status: "Resolved",
    statusChangedBy: 3, statusChangedAt: cutoff, statusChangeNote: "Checked register", resolvedAt: cutoff };
  const calls = mockApi(t, () => ({ items: [dto], totalCount: 1, page: 1, pageSize: 10 }));
  const response = await alerts.getZoneAlerts("2", {
    page: 1, pageSize: 10, sort: { field: "createdAt", direction: "desc" }, search: "",
    status: "Unresolved", severity: "Critical", type: "Low consumption", meterId: "9",
  });
  assert.deepEqual(calls[0].params, {
    zoneId: "2", severity: "Critical", unresolved: true, type: "Low consumption", meterId: "9",
    sort: "-createdAt", page: 1, pageSize: 10,
  });
  assert.equal(response.data[0].statusChangedBy, 3);
  assert.equal(response.data[0].statusChangedAt, cutoff);
  assert.equal(response.data[0].resolvedAt, cutoff);
  assert.equal(response.data[0].statusChangeNote, "Checked register");
  assert.equal(alerts.canTransition("Acknowledged", "acknowledge"), false);
  assert.equal(alerts.canTransition("Acknowledged", "resolve"), true);
  assert.equal(alerts.canTransition("Resolved", "resolve"), false);
  assert.equal(alerts.validateAlertNote("resolve", `  ${"x".repeat(500)}  `), undefined);
  assert.match(alerts.validateAlertNote("resolve", "x".repeat(501)), /500 characters/);
  await assert.rejects(alerts.changeAlertStatus("25", "resolve", "  "), /resolution note/);
  await alerts.changeAlertStatus("25", "acknowledge", "");
  await alerts.changeAlertStatus("25", "resolve", " Checked register ");
  assert.deepEqual(calls.slice(1).map(({ method, url, data }) => [method, url, JSON.parse(data)]), [
    ["post", "/api/v1/alerts/25/acknowledge", { note: null }],
    ["post", "/api/v1/alerts/25/resolve", { note: "Checked register" }],
  ]);
});

test("customer meter alert retrieval uses a paged read with no administrator action", async (t) => {
  const calls = mockApi(t, () => ({
    items: [{ id: 30, meterId: 9, meterNumber: meter.id, status: "Open" }],
    totalCount: 11, page: 2, pageSize: 10,
  }));
  const result = await alerts.getCustomerMeterAlerts(2, 10, new AbortController().signal);
  assert.deepEqual(calls.map(({ url, method, params }) => [url, method, params]), [
    ["/api/v1/alerts", "get", { page: 2, pageSize: 10, sort: "-createdAt" }],
  ]);
  assert.equal(result.data[0].meterId, meter.id);
  assert.equal(result.items, 11);
});

test("meter links select an owned meter and fall back safely for an unknown meter", () => {
  const meters = [{ ...meter, status: "Active" }, { ...meter, id: "M-1010", status: "Deactivated" }];
  assert.equal(meterData.selectCustomerMeter(meters, "M-1010"), meters[1]);
  assert.equal(meterData.selectCustomerMeter(meters, "different-customer"), meters[0]);
  assert.equal(meterData.selectCustomerMeter([], meter.id), undefined);
});

test("automatic alert notifications retain unread state and link to real role routes", async () => {
  const backend = await readFile(new URL("../../backend/Mdms.Api/Features/Notifications/AutomaticAlertNotifications.cs", import.meta.url), "utf8");
  const routes = await readFile(new URL("../src/app/routes.tsx", import.meta.url), "utf8");
  for (const [backendRole, reactRole, area, child] of [
    ["Customer", "customer", "user", "meter-data"],
    ["ZoneAdmin", "zone_admin", "zone", "alerts"],
  ]) {
    const link = `/${area}/${child}`;
    assert.ok(backend.includes(`RoleValues.${backendRole} => "${link}"`));
    const notification = inbox.mapNotification("3")({ id: 8, type: "Alert", read: false, link });
    assert.equal(notification.read, false);
    assert.equal(notification.link, link);
    const start = routes.indexOf(`path: "/${area}"`);
    const protectedRoutes = routes.slice(start).split(/\n\s+\/\/ /, 1)[0];
    assert.ok(protectedRoutes.includes(`roles={["${reactRole}"]}`));
    assert.ok(protectedRoutes.includes(`path: "${child}"`));
  }
});
