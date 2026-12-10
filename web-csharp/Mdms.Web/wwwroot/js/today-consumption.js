// "Today's Cumulative Consumption" cards (Views/Shared/_TodayConsumption.cshtml).
// The numbers come from the API through the MVC refresh endpoint in data-refresh-url (the JWT stays
// in the cookie). Each chart is created once and then updated in place: the app's shared poller
// (dashboard-polling.js) asks again every 10 s, never overlaps requests, pauses in hidden tabs and
// keeps the last chart when a request fails.
import { PollingAccessError, getRefreshJson, startPolling } from "./dashboard-polling.js";

const istMs = 330 * 60_000;
const dayMs = 86_400_000;
const requestTimeout = 15_000;
const kwh = new Intl.NumberFormat("en-IN", { minimumFractionDigits: 3, maximumFractionDigits: 3 });
const tick = new Intl.NumberFormat("en-IN", { maximumFractionDigits: 3 });
const clock = new Intl.DateTimeFormat("en-US", {
    timeZone: "Asia/Kolkata", hour: "2-digit", minute: "2-digit", second: "2-digit", hour12: true
});
const fullDate = new Intl.DateTimeFormat("en-GB", { timeZone: "UTC", day: "2-digit", month: "short", year: "numeric" });

// ---------- data ----------

function check(condition) {
    if (!condition) throw new Error("Invalid consumption data.");
}

function validDay(today) {
    check(today && typeof today.date === "string" && /^\d{4}-\d{2}-\d{2}$/.test(today.date));
    check(Number.isInteger(today.bucketMinutes) && today.bucketMinutes > 0 && 1440 % today.bucketMinutes === 0);
    check(Number.isFinite(Date.parse(today.asOf)) && Number.isFinite(today.totalConsumptionKwh));
    check(Number.isInteger(today.reportingMeterCount) && Array.isArray(today.points));
    check(today.lastReadingAt == null || Number.isFinite(Date.parse(today.lastReadingAt)));
    for (const p of today.points) {
        check(Number.isFinite(Date.parse(p.time)) && Number.isFinite(p.consumptionKwh) &&
            Number.isFinite(p.cumulativeConsumptionKwh) && Number.isInteger(p.readingCount));
    }
    return today;
}

const minuteOfDay = iso => Math.floor((((Date.parse(iso) + istMs) % dayMs) + dayMs) % dayMs / 60_000);

const clockLabel = minutes =>
    String(Math.floor(minutes / 60) % 24).padStart(2, "0") + ":" + String(minutes % 60).padStart(2, "0");

/**
 * One shared time axis: from the first five-minute window with readings up to the current window
 * (never later). Windows without readings stay null, so the line shows a gap there instead of a
 * made-up value; a measured 0 kWh window is a real point.
 */
function timeline(days, asOf) {
    const size = days[0].bucketMinutes;
    const windows = days.flatMap(d => d.points.map(p => Math.floor(minuteOfDay(p.time) / size)));
    if (windows.length === 0) return null;
    const first = Math.min(...windows);
    const last = Math.max(Math.floor(minuteOfDay(asOf) / size), ...windows);
    const labels = [];
    for (let w = first; w <= last; w++) labels.push(clockLabel(w * size));
    return {
        labels,
        size,
        series(day) {
            const values = Array(labels.length).fill(null);
            const meta = Array(labels.length).fill(null);
            for (const p of day.points) {
                const index = Math.floor(minuteOfDay(p.time) / size) - first;
                values[index] = p.cumulativeConsumptionKwh;
                meta[index] = p;
            }
            return { values, meta };
        }
    };
}

// ---------- Chart.js ----------

function chartLibrary() {
    if (globalThis.Chart) return Promise.resolve(globalThis.Chart);
    const src = document.querySelector("script[data-chartjs]")?.dataset.chartjs;
    if (!src) return Promise.reject(new Error("Chart.js is not available."));
    const href = new URL(src, document.baseURI).href;
    // charts.js may already be loading the same file for the other charts on the page.
    let lib = Array.from(document.scripts).find(s => s.src === href);
    if (!lib) {
        lib = document.createElement("script");
        lib.src = src;
        document.head.appendChild(lib);
    }
    return new Promise((resolve, reject) => {
        lib.addEventListener("load", () => resolve(globalThis.Chart), { once: true });
        lib.addEventListener("error", () => reject(new Error("Chart.js could not be loaded.")), { once: true });
        if (globalThis.Chart) resolve(globalThis.Chart);
    });
}

function css(name) {
    return getComputedStyle(document.documentElement).getPropertyValue(name).trim();
}

function theme() {
    const series = [];
    for (let i = 1; i <= 8; i++) series.push(css("--series-" + i));
    return { text: css("--text-muted"), grid: css("--chart-grid"), surface: css("--surface"), single: css("--chart-1"), series };
}

// The theme colours can be any CSS colour; Chart.js needs rgba() for the soft area fill.
function withAlpha(color, alpha) {
    const canvas = document.createElement("canvas");
    canvas.width = canvas.height = 1;
    const context = canvas.getContext("2d", { willReadFrequently: true });
    context.fillStyle = color;
    context.fillRect(0, 0, 1, 1);
    const [r, g, b] = context.getImageData(0, 0, 1, 1).data;
    return `rgba(${r}, ${g}, ${b}, ${alpha})`;
}

function lastValueIndex(data) {
    for (let i = data.length - 1; i >= 0; i--) if (data[i] != null) return i;
    return -1;
}

// Points only where they help: the latest value, and windows with no neighbours (else invisible).
function pointRadius(context) {
    const data = context.dataset.data;
    const i = context.dataIndex;
    if (data[i] == null) return 0;
    return i === lastValueIndex(data) || (data[i - 1] == null && data[i + 1] == null) ? 3 : 0;
}

// A piece of line next to a window without readings (a null value, which Chart.js marks as skipped).
const isGap = context => context.p0.skip || context.p1.skip;

function styleDataset(dataset, color, t, area, dash) {
    Object.assign(dataset, {
        borderColor: color,
        gapColor: withAlpha(color, 0.45),
        backgroundColor: area ? withAlpha(color, 0.12) : color,
        pointBackgroundColor: color,
        pointBorderColor: t.surface,
        fill: area ? "origin" : false,
        borderDash: dash
    });
}

function newDataset(key, label, color, t, area, dash) {
    // Windows without readings stay null (no value is invented), but the line goes on across
    // them as a faint dashed segment, so earlier readings stay connected to the rest of the day.
    const dataset = {
        key, label, data: [], meta: [], borderWidth: 2, tension: 0.25, spanGaps: true,
        pointRadius, pointHoverRadius: 4,
        segment: {
            borderDash: context => isGap(context) ? [5, 5] : undefined,
            borderColor: context => isGap(context) ? dataset.gapColor : undefined
        }
    };
    styleDataset(dataset, color, t, area, dash);
    return dataset;
}

function windowTitle(label, size) {
    const [h, m] = label.split(":").map(Number);
    return `${label}–${clockLabel(h * 60 + m + size)} IST`;
}

function createChart(Chart, canvas, t, many, sizeRef) {
    Chart.defaults.font.family = getComputedStyle(document.body).fontFamily;
    return new Chart(canvas, {
        type: "line",
        data: { labels: [], datasets: [] },
        options: {
            responsive: true,
            maintainAspectRatio: false,
            animation: false,
            interaction: { mode: "index", intersect: false },
            plugins: {
                legend: { display: many, position: "bottom", labels: { color: t.text, boxWidth: 12, usePointStyle: true } },
                tooltip: {
                    filter: item => item.parsed.y != null,
                    itemSort: (a, b) => b.parsed.y - a.parsed.y,
                    callbacks: {
                        title: items => items.length ? windowTitle(items[0].label, sizeRef.size) : "",
                        label: item => (many ? item.dataset.label : "Since midnight") + ": " + kwh.format(item.parsed.y) + " kWh",
                        afterLabel: item => {
                            const p = item.dataset.meta[item.dataIndex];
                            return many || !p ? "" :
                                `In this window: ${kwh.format(p.consumptionKwh)} kWh · ${p.readingCount} reading${p.readingCount === 1 ? "" : "s"}`;
                        }
                    }
                }
            },
            scales: {
                x: {
                    ticks: { color: t.text, autoSkip: true, maxTicksLimit: 8, maxRotation: 0 },
                    grid: { display: false }, border: { color: t.grid },
                    title: { display: true, text: "Time (IST)", color: t.text }
                },
                y: {
                    beginAtZero: true,
                    ticks: { color: t.text, callback: value => tick.format(value) },
                    grid: { color: t.grid }, border: { display: false },
                    title: { display: true, text: "Cumulative kWh", color: t.text }
                }
            }
        }
    });
}

// ---------- one card ----------

function setText(root, selector, value) {
    const node = root.querySelector(selector);
    if (node && node.textContent !== value) node.textContent = value;
}

function createView(root, Chart) {
    const byZone = root.dataset.byZone === "true";
    const charts = new Map();
    const sizeRef = { size: 5 };
    let colors = theme();
    let zoneColors = new Map();

    function plot(key, rows) {
        const canvas = root.querySelector(`[data-today-chart="${key}"]`);
        if (!canvas) return;
        const box = root.querySelector(`[data-today-plot="${key}"]`);
        const empty = root.querySelector(`[data-today-empty="${key}"]`);
        const hasData = rows !== null && rows.length > 0;
        if (empty) empty.hidden = hasData;
        box.hidden = !hasData;
        if (!hasData) return;

        let chart = charts.get(key);
        if (!chart) {
            chart = createChart(Chart, canvas, colors, key === "zones", sizeRef);
            charts.set(key, chart);
        }
        const datasets = chart.data.datasets;
        const sameSet = datasets.length === rows.length && datasets.every((d, i) => d.key === rows[i].key);
        if (sameSet) {
            // The usual case: same lines, new numbers. Hidden lines (legend) stay hidden.
            rows.forEach((row, i) => {
                datasets[i].label = row.label;
                datasets[i].data = row.values;
                datasets[i].meta = row.meta;
            });
        } else {
            // A zone started reporting (or a new zone): rebuild the list but keep what the user hid.
            const hidden = new Set(datasets.filter((_, i) => !chart.isDatasetVisible(i)).map(d => d.key));
            const previous = new Map(datasets.map(d => [d.key, d]));
            chart.data.datasets = rows.map(row => {
                const dataset = previous.get(row.key) ?? newDataset(row.key, row.label, row.color, colors, row.area, row.dash);
                Object.assign(dataset, { label: row.label, data: row.values, meta: row.meta });
                return dataset;
            });
            chart.update("none");
            chart.data.datasets.forEach((d, i) => chart.setDatasetVisibility(i, !hidden.has(d.key)));
        }
        chart.data.labels = rows.labels;
        chart.update("none");
    }

    function zoneStyle(zoneId, index) {
        if (!zoneColors.has(zoneId)) zoneColors.set(zoneId, index);
        const slot = zoneColors.get(zoneId);
        const palette = colors.series;
        // Past eight zones the colours repeat, so the line pattern changes instead.
        const dash = slot < palette.length ? [] : slot < palette.length * 2 ? [6, 3] : [2, 2];
        return { color: palette[slot % palette.length], dash };
    }

    function render(data) {
        const total = validDay(byZone ? data?.enterprise : data);
        const zones = byZone ? data.zones : [];
        if (byZone) {
            check(Array.isArray(zones));
            zones.forEach(z => {
                check(Number.isInteger(z.zoneId) && typeof z.zoneName === "string");
                validDay(z.consumption);
            });
        }
        sizeRef.size = total.bucketMinutes;

        setText(root, "[data-today-total]", kwh.format(total.totalConsumptionKwh) + " kWh");
        setText(root, "[data-today-meters]", String(total.reportingMeterCount));
        setText(root, "[data-today-updated]", total.lastReadingAt ? clock.format(new Date(total.lastReadingAt)) + " IST" : "No readings yet");
        setText(root, "[data-today-date]", "today, " + fullDate.format(new Date(total.date + "T00:00:00Z")) + " (IST)");
        root.querySelector("[data-today-error]").hidden = true;

        const axis = timeline([total], total.asOf);
        const single = axis ? Object.assign([{ key: "total", label: "Today", color: colors.single, area: true, dash: [], ...axis.series(total) }],
            { labels: axis.labels }) : null;
        plot("total", single);
        root.querySelector('[data-today-chart="total"]')?.setAttribute("aria-label",
            `Today's cumulative consumption: ${kwh.format(total.totalConsumptionKwh)} kWh from ${total.reportingMeterCount} meters`);

        if (byZone) {
            const reporting = zones.filter(z => z.consumption.points.length > 0);
            zones.forEach((z, index) => zoneStyle(z.zoneId, index));
            const rows = axis ? Object.assign(reporting.map(z => ({
                key: "zone-" + z.zoneId,
                label: `${z.zoneName} (${kwh.format(z.consumption.totalConsumptionKwh)} kWh)`,
                area: false,
                ...zoneStyle(z.zoneId, 0),
                ...axis.series(z.consumption)
            })), { labels: axis.labels }) : null;
            plot("zones", rows);
            const quiet = zones.filter(z => z.consumption.points.length === 0).map(z => z.zoneName);
            const note = root.querySelector("[data-today-quiet-zones]");
            note.hidden = quiet.length === 0 || !axis;
            setText(root, "[data-today-quiet-zones]", quiet.length ? "No readings today: " + quiet.join(", ") + "." : "");
        }
    }

    function restyle() {
        colors = theme();
        for (const [key, chart] of charts) {
            const many = key === "zones";
            chart.data.datasets.forEach(d => {
                const style = many ? zoneStyle(Number(d.key.slice(5)), 0) : { color: colors.single, dash: [] };
                styleDataset(d, style.color, colors, !many, style.dash);
            });
            const { x, y } = chart.options.scales;
            x.ticks.color = y.ticks.color = x.title.color = y.title.color = colors.text;
            x.border.color = y.grid.color = colors.grid;
            chart.options.plugins.legend.labels.color = colors.text;
            chart.update("none");
        }
    }

    function state(text, failed = false) {
        // "Updating" lasts a moment every 10 s; keep showing "Live" instead of flickering.
        if (text === "Updating") return;
        setText(root, "[data-today-state]", text);
        const error = root.querySelector("[data-today-error]");
        error.hidden = !(failed || text === "Reconnecting");
    }

    return { render, restyle, state };
}

async function start(root) {
    const url = root.dataset.refreshUrl;
    let view;
    try {
        view = createView(root, await chartLibrary());
    } catch {
        setText(root, "[data-today-state]", "Chart unavailable");
        root.querySelector("[data-today-error]").hidden = false;
        return;
    }

    const run = async (signal, assertCurrent) => {
        const data = await getRefreshJson(url, signal);
        assertCurrent();
        view.render(data);
        return new Date().toISOString();
    };

    // First load right away; the poller then takes over every 10 s.
    let initialState = "Live";
    const request = new AbortController();
    const timeout = setTimeout(() => request.abort(), requestTimeout);
    try {
        await run(request.signal, () => request.signal.throwIfAborted());
    } catch (error) {
        if (error instanceof PollingAccessError) {
            view.state("Connection paused", true);
            return;
        }
        initialState = "Reconnecting";
    } finally {
        clearTimeout(timeout);
    }
    startPolling(root, { run, state: view.state, synced: () => {}, initialState });

    // Light / dark switch: recolour the same charts (no new chart instances).
    const observer = new MutationObserver(() => {
        if (!root.isConnected) observer.disconnect();
        else view.restyle();
    });
    observer.observe(document.documentElement, { attributes: true, attributeFilter: ["data-theme"] });
}

document.querySelectorAll("[data-today-consumption]").forEach(root => {
    if (root.dataset.todayStarted) return;
    root.dataset.todayStarted = "true";
    start(root);
});
