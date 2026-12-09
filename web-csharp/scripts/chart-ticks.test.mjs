import assert from "node:assert/strict";
import { readFileSync } from "node:fs";
import { test } from "node:test";
import { runInNewContext } from "node:vm";

const script = readFileSync(new URL("../Mdms.Web/wwwroot/js/charts.js", import.meta.url), "utf8");

function chartOptions(unit) {
    let options;
    class Chart {
        static defaults = { font: {} };
        constructor(_canvas, config) { options = config.options; }
    }
    const canvas = { dataset: { chart: JSON.stringify({
        type: "line", unit, labels: ["01:00"], series: [{ label: "Consumption", values: [0.006] }]
    }) } };
    runInNewContext(script, {
        Chart,
        document: {
            querySelectorAll: () => [canvas], documentElement: {}, body: {},
        },
        window: { Chart, matchMedia: () => ({ matches: false }) },
        getComputedStyle: () => ({ getPropertyValue: () => "" }),
        MutationObserver: class { observe() {} },
    });
    return options;
}

function labels(options, values) {
    const ticks = values.map(value => ({ value }));
    return ticks.map((tick, index) => options.scales.y.ticks.callback(tick.value, index, ticks));
}

test("small consumption ticks have distinct labels and keep the original tooltip and unit", () => {
    const options = chartOptions("kWh");

    assert.deepEqual(labels(options, [0, 0.002, 0.004, 0.006, 0.008]), ["0", "0.002", "0.004", "0.006", "0.008"]);
    assert.deepEqual(labels(options, [0, 0.0002, 0.0004]), ["0", "0.0002", "0.0004"]);
    assert.deepEqual(labels(options, [0.01, 0.011, 0.03]), ["0.01", "0.011", "0.03"]);
    assert.equal(options.scales.y.title.text, "kWh");
    assert.equal(options.plugins.tooltip.callbacks.label({ parsed: { y: 0.006 } }), "0.01 kWh");
});

test("ordinary consumption and other chart units retain the existing number formatting", () => {
    assert.deepEqual(labels(chartOptions("kWh"), [0, 1234.125, 2468.25]), ["0", "1,234.13", "2,468.25"]);
    assert.deepEqual(labels(chartOptions("INR"), [0, 0.002, 0.004, 0.006]), ["0", "0", "0", "0.01"]);
});
