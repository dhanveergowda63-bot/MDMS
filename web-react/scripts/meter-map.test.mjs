import assert from "node:assert/strict";
import { after, test } from "node:test";
import { createServer } from "vite";

const vite = await createServer({
  configFile: false,
  optimizeDeps: { noDiscovery: true, include: [] },
  server: { middlewareMode: true, ws: false },
});
after(() => vite.close());

const [{ hasCoordinates, markerBounds, parseCoordinate, roundCoordinate },
  { classifyMeter, getMeterLocations, noMeterAlerts, summarizeMeterAlerts },
  { validateMeterForm }, { mapAlert, mapMeter }, { checkMeterImport }] = await Promise.all([
  vite.ssrLoadModule("/src/shared/maps/geography.ts"),
  vite.ssrLoadModule("/src/features/zone/utils/meterMapStatus.ts"),
  vite.ssrLoadModule("/src/features/zone/utils/validation.ts"),
  vite.ssrLoadModule("/src/services/mdms.ts"),
  vite.ssrLoadModule("/src/features/zone/utils/csvImport.ts"),
]);

test("validates coordinate pairs without coercing missing values to zero", () => {
  for (const [latitude, longitude] of [[12.345678, -45.678912], [0, -180], [-90, 0], [0, 0]]) {
    assert.equal(hasCoordinates({ latitude, longitude }), true);
  }
  for (const [latitude, longitude] of [[null, null], [null, 0], [0, undefined], ["0", 1], ["", 0], [91, 0], [0, -181], [NaN, 0], [0, Infinity]]) {
    assert.equal(hasCoordinates({ latitude, longitude }), false);
  }
  assert.equal(Number.isNaN(parseCoordinate("")), true);
  assert.equal(Number.isNaN(parseCoordinate("12 north")), true);
  assert.equal(parseCoordinate(" 0 "), 0);
  assert.equal(roundCoordinate(-12.3456789), -12.345679);
});

test("manual creation requires two coordinates and unmapped edits can leave both blank", () => {
  const details = { meterId: "M-1234", ownerId: "2", address: "12 Sample Road", tariffCategory: "Domestic", installedDate: "2025-01-01", latitude: "", longitude: "" };
  const add = { requireCoordinates: true };
  assert.deepEqual(validateMeterForm(details), {});
  assert.deepEqual(Object.keys(validateMeterForm(details, add)), ["latitude", "longitude"]);
  assert.deepEqual(validateMeterForm({ ...details, latitude: "0", longitude: "-12.123456" }, add), {});
  assert.deepEqual(Object.keys(validateMeterForm({ ...details, latitude: "0" })), ["longitude"]);
  assert.deepEqual(Object.keys(validateMeterForm({ ...details, latitude: "90.0000001", longitude: "east" })), ["latitude", "longitude"]);
  assert.deepEqual(Object.keys(validateMeterForm({ ...details, latitude: "0x12", longitude: "0" })), ["latitude"]);
});

test("normalizes meter numbers before validating the create contract", () => {
  const fields = { meterId: " m-1234 ", ownerId: "2", address: "12 Sample Road", tariffCategory: "Domestic", installedDate: "2025-01-01", latitude: "0", longitude: "0" };
  assert.deepEqual(validateMeterForm(fields, { requireCoordinates: true }), {});
  assert.deepEqual(Object.keys(validateMeterForm({ ...fields, meterId: "M-123" })), ["meterId"]);
  assert.deepEqual(validateMeterForm({ ...fields, meterId: `M-${"1".repeat(18)}` }), {});
  assert.deepEqual(Object.keys(validateMeterForm({ ...fields, meterId: `M-${"1".repeat(19)}` })), ["meterId"]);
  assert.deepEqual(Object.keys(validateMeterForm({ ...fields, installedDate: "2025-02-30", tariffCategory: "Other" })), ["tariffCategory", "installedDate"]);
  assert.deepEqual(validateMeterForm({ ...fields, meterId: "LEGACY-1" }, { editing: true }), {});
  assert.deepEqual(validateMeterForm({ ...fields, ownerId: "" }, { requireOwner: false }), {});
});

test("coverage includes deactivated and unmapped meters once and ignores other zones", () => {
  const meter = { id: "M-1234", zoneId: "1", status: "Deactivated", latitude: 0, longitude: 45 };
  const unmapped = { ...meter, id: "M-1235", latitude: null, longitude: null };
  const invalid = { ...meter, id: "M-1236", longitude: 300 };
  const { coverage, ...locations } = getMeterLocations([meter, meter, unmapped, invalid, { ...meter, id: "M-1237", zoneId: "2" }], "1");
  assert.equal(coverage.toFixed(1), "33.3");
  assert.deepEqual(locations, {
    total: 3, mapped: [meter], unmapped: [unmapped, invalid],
  });
  assert.deepEqual(getMeterLocations([], "1"), { total: 0, coverage: 0, mapped: [], unmapped: [] });
});

test("existing CSV format imports meter rows without coordinate columns", () => {
  const text = "meterNumber,ownerEmail,address,tariffCategory,installedDate\nM-1234,fixture@example.test,12 Sample Road,Domestic,2025-01-01";
  const result = checkMeterImport(text, {
    meterNumbers: new Set(),
    customersByEmail: new Map([["fixture@example.test", { id: "2", status: "Active" }]]),
  });
  assert.deepEqual(result.fileErrors, []);
  assert.deepEqual(result.rows.map(({ errors }) => errors), [[]]);
});

test("associates open and acknowledged alerts by mapped meter number and excludes resolved alerts", () => {
  const meter = mapMeter({ id: 42, meterNumber: "M-1234", zoneId: 1, latitude: 0, longitude: -45.123456 });
  const alertDto = { id: 10, meterId: 42, meterNumber: meter.id, zoneId: 1, severity: "Critical", createdAt: "2026-12-01T03:00:00Z" };
  const open = mapAlert({ ...alertDto, status: "Open" });
  const acknowledged = mapAlert({ ...alertDto, id: 11, status: "Acknowledged", createdAt: "2026-12-01T04:00:00Z" });
  const warning = mapAlert({ ...alertDto, id: 12, status: "Open", severity: "Warning" });
  const resolved = mapAlert({ ...alertDto, id: 13, status: "Resolved", createdAt: "2026-12-02T04:00:00Z" });
  const otherZone = mapAlert({ ...alertDto, id: 14, meterNumber: "M-4321", zoneId: 2, status: "Open" });
  const summaries = summarizeMeterAlerts([open, open, acknowledged, warning, resolved, otherZone], meter.zoneId);

  assert.equal(meter.latitude, 0);
  assert.equal(meter.longitude, -45.123456);
  assert.equal(summaries.size, 1);
  assert.equal(summaries.has("42"), false);
  assert.deepEqual(summaries.get(meter.id), { openCritical: 1, acknowledgedCritical: 1, warning: 1, latest: acknowledged });
});

test("marker status follows alert precedence and handles unavailable alerts", () => {
  const warning = { ...noMeterAlerts, warning: 1 };
  const critical = { ...warning, acknowledgedCritical: 1 };
  assert.equal(classifyMeter("Deactivated", critical), "Deactivated");
  assert.equal(classifyMeter("Active", critical), "Critical");
  assert.equal(classifyMeter("Pending", warning), "Warning");
  assert.equal(classifyMeter("Active", warning), "Warning");
  assert.equal(classifyMeter("Pending", noMeterAlerts), "Pending");
  assert.equal(classifyMeter("Active", noMeterAlerts), "Healthy");
  assert.equal(classifyMeter("Active", undefined), "Unknown");
  assert.equal(classifyMeter("Pending", undefined), "Pending");
});

test("fits single coordinates and bounds that cross the antimeridian", () => {
  assert.equal(markerBounds([]), null);
  assert.deepEqual(markerBounds([{ latitude: 0, longitude: 10 }]), [[10, 0], [10, 0]]);
  assert.deepEqual(markerBounds([{ latitude: 0, longitude: 179 }, { latitude: 5, longitude: -179 }]), [[179, 0], [181, 5]]);
});
