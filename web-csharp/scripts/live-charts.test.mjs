import assert from "node:assert/strict";
import { test } from "node:test";
import { createMeterBuckets, updateLiveChart } from "../Mdms.Web/wwwroot/js/live-charts.js";
import { createReadingPoll } from "../Mdms.Web/wwwroot/js/dashboard-polling.js";

const day = "2026-12-08";
const cutoff = "2026-12-08T05:30:00.123456+00:00";
const reading = (readingId, readAt, consumptionKwh = 1) => ({ readingId, readAt, consumptionKwh, registerKwh: 99999 });
function meter(options = {}) {
    return createMeterBuckets({
        range: "day", anchor: day, cursor: cutoff, pinned: false,
        values: Array(24).fill(0), hasReadings: false, ...options
    });
}

test("initial cutoff excludes snapshot readings and includes later microseconds in the same IST hour", () => {
    const seed = Array(24).fill(0);
    seed[11] = 2.125;
    const apply = meter({ values: seed, hasReadings: true });
    const drawn = [];
    const later = reading(2, "2026-12-08T05:30:00.123457Z", .125);
    apply([later, reading(1, cutoff, 2.125), later, reading(3, "2026-12-08T11:59:59.999999+05:30", .75),
        reading(4, "2026-12-08T12:00:00.000000+05:30", .5)], result => drawn.push(result));
    const result = drawn[0];
    assert.equal(result.values[11], 3);
    assert.equal(result.values[12], .5);
    assert.equal(new Set(result.labels).size, 24);
    assert.equal(result.labels[11], "11:00");
    assert.equal(result.labels[12], "12:00");
    apply([later], () => assert.fail("A duplicate cannot change consumption"));
    apply([], () => assert.fail("An empty response cannot change consumption"));
});

test("IST midnight rolls the day without mixing hours and a pinned chart stays historical", () => {
    const before = reading(1, "2026-12-08T18:29:59.999999Z", 4);
    const after = reading(2, "2026-12-08T18:30:00.000001Z", 1);
    const results = [];
    const apply = meter();
    apply([before], result => results.push(result));
    apply([after], result => results.push(result));
    assert.equal(results[0].values[23], 4);
    assert.equal(results[1].values[23], 0);
    assert.equal(results[1].values[0], 1);
    assert.match(results[1].description, /^09 Dec 2026$/);
    const pinned = meter({ pinned: true });
    pinned([before], result => assert.equal(result.values[23], 4));
    pinned([after], () => assert.fail("The historical date must not roll"));
});

test("keeps seven IST days, calendar-month week slots, and twelve rolling months", () => {
    const draw = [];
    meter({ range: "week", hasReadings: true, values: [1, 2, 3, 4, 5, 6, 7] })(
        [reading(9, "2026-12-08T19:00:00Z", 8)], result => draw.push(result));
    assert.deepEqual(draw.at(-1).values, [2, 3, 4, 5, 6, 7, 8]);
    assert.equal(draw.at(-1).labels.length, 7);
    const month = meter({ range: "month", cursor: null, values: [0, 0, 0, 0, 0] });
    month([reading(1, "2026-12-07T18:30:00Z", 2), reading(2, "2026-12-30T19:00:00Z", 3)], result => draw.push(result));
    assert.deepEqual(draw.at(-1).values, [0, 2, 0, 0, 3]);
    month([reading(3, "2026-12-31T18:30:00Z", 1)], result => draw.push(result));
    assert.deepEqual(draw.at(-1).values, [1, 0, 0, 0, 0]);
    const year = meter({ range: "year", cursor: null, values: Array.from({ length: 12 }, (_, i) => i + 1), hasReadings: true });
    year([reading(4, "2026-12-31T18:30:00Z", 3)], result => draw.push(result));
    assert.equal(draw.at(-1).labels.length, 12);
    assert.equal(draw.at(-1).values[0], 2);
    assert.equal(draw.at(-1).labels.at(-1), "Jan 2027");
    assert.equal(draw.at(-1).values.at(-1), 3);
});

test("the first real zero reading displays a zero chart, and old replays are ignored past the recent-ID bound", () => {
    const apply = meter({ cursor: null });
    const all = Array.from({ length: 150 }, (_, i) =>
        reading(i + 1, "2026-12-08T05:30:00." + String(i).padStart(6, "0") + "Z", i === 0 ? 0 : .001));
    const drawn = [];
    const draw = result => drawn.push(result);
    apply(all.slice(0, 1), draw);
    assert.equal(drawn[0].hasReadings, true);
    assert.equal(drawn[0].values[11], 0);
    apply(all.slice(1, 100), draw);
    apply(all.slice(100), draw);
    assert.equal(drawn.at(-1).values[11], .149);
    apply(all.slice(0, 10), () => assert.fail("Old replays must not change the chart"));
});

test("an empty meter follows the first recorded IST day even when it predates today's empty chart", () => {
    const apply = meter({ cursor: "0001-01-01T00:00:00.000000+00:00", awaitingFirst: true });
    apply([reading(1, "2026-12-07T06:30:00Z", 1)], result => {
        assert.equal(result.description, "07 Dec 2026");
        assert.equal(result.values[12], 1);
    });
});

test("a failed chart draw keeps the cursor and buckets, then backlog resumes without skipping", async () => {
    const apply = meter();
    const calls = [];
    const points = [];
    const t1 = "2026-12-08T05:30:00.123457+00:00";
    const t2 = "2026-12-08T05:30:00.123458+00:00";
    let fail = true;
    const poll = createReadingPoll(126, cutoff, async after => {
        calls.push(after);
        const first = after === cutoff;
        return {
            meterId: 126, readings: [reading(first ? 1 : 2, first ? t1 : t2, .25)],
            nextCursor: first ? t1 : t2, hasMore: first, serverTime: t2
        };
    }, page => apply(page.readings, result => {
        if (page.nextCursor === t2 && fail) throw new Error("draw failed");
        points.push(result.values[11]);
    }));
    await assert.rejects(poll(undefined, () => {}), /draw failed/);
    assert.deepEqual(points, [.25]);
    fail = false;
    await poll(undefined, () => {});
    assert.deepEqual(calls, [cutoff, t1, t1]);
    assert.deepEqual(points, [.25, .5]);
});

test("a new meter and range use a separate snapshot and reject an obsolete meter response", async () => {
    const old = meter();
    old([reading(1, "2026-12-08T05:30:00.123457Z", 5)], result => assert.equal(result.values[11], 5));
    const current = meter({ range: "week", values: [0, 0, 0, 0, 0, 0, 2], hasReadings: true });
    const obsolete = createReadingPoll(222, cutoff, async () => ({
        meterId: 126, readings: [], hasMore: false, nextCursor: cutoff, serverTime: cutoff
    }), () => assert.fail("The previous meter cannot update this chart"));
    await assert.rejects(obsolete(undefined, () => {}), /Invalid incremental readings/);
    current([reading(1, "2026-12-08T05:30:00.123457Z", 1)], result => {
        assert.equal(result.labels.length, 7);
        assert.equal(result.values.at(-1), 3);
    });
});

function chartRoot(key, labels = ["initial"], values = [1], hidden = false) {
    const canvas = { parentElement: { hidden }, dataset: {
        chart: JSON.stringify({ labels, series: [{ label: "Consumption", values }] }),
        chartTitle: "Consumption"
    }};
    const root = { querySelector: selector => selector === '[data-live-chart="' + key + '"]' ? canvas : null };
    return { root, canvas };
}

test("reuses data arrays and the Chart.js instance, stores live values for redraw, and can reveal an empty chart", context => {
    const { root, canvas } = chartRoot("enterprise", [], [], true);
    const labels = [], values = [];
    const modes = [];
    let resized = 0;
    const chart = { data: { labels, datasets: [{ data: values, borderColor: "teal" }] },
        update: mode => modes.push(mode), resize: () => resized++ };
    context.mock.method(globalThis, "setTimeout", () => assert.fail("Chart updates must not create timers"));
    const previous = globalThis.Chart;
    globalThis.Chart = { getChart: target => target === canvas ? chart : undefined };
    context.after(() => { globalThis.Chart = previous; });
    updateLiveChart(root, "enterprise", { labels: ["North"], values: [3], hasReadings: true });
    assert.equal(canvas.parentElement.hidden, false);
    assert.equal(chart.data.labels, labels);
    assert.equal(chart.data.datasets[0].data, values);
    assert.deepEqual(labels, ["North"]);
    assert.deepEqual(values, [3]);
    assert.equal(chart.data.datasets[0].borderColor, "teal");
    assert.deepEqual(modes, ["none"]);
    assert.equal(resized, 1);
    assert.deepEqual(JSON.parse(canvas.dataset.chart).series[0].values, [3]);
    updateLiveChart(root, "enterprise", { labels: ["North"], values: [3], hasReadings: true });
    assert.deepEqual(modes, ["none"]);
});

test("invalid or failed updates preserve the last valid chart", context => {
    const { root, canvas } = chartRoot("zone");
    const chart = { data: { labels: ["initial"], datasets: [{ data: [1] }] },
        update: () => { throw new Error("render failed"); } };
    const previous = globalThis.Chart;
    globalThis.Chart = { getChart: () => chart };
    context.after(() => { globalThis.Chart = previous; });
    const initial = canvas.dataset.chart;
    assert.throws(() => updateLiveChart(root, "zone", { labels: [], values: [2], hasReadings: true }), /Invalid consumption/);
    assert.throws(() => updateLiveChart(root, "zone", { labels: ["updated"], values: [2], hasReadings: true }), /render failed/);
    assert.equal(canvas.dataset.chart, initial);
    assert.deepEqual(chart.data.labels, ["initial"]);
    assert.deepEqual(chart.data.datasets[0].data, [1]);
});
