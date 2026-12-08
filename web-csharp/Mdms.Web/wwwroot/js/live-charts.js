const dayMs = 86_400_000;
const hourMs = 3_600_000;
const istMs = 330 * 60_000;
const recentLimit = 100;
const dayLabel = new Intl.DateTimeFormat("en-GB", { day: "2-digit", month: "short", timeZone: "UTC" });
const fullDate = new Intl.DateTimeFormat("en-GB", { day: "2-digit", month: "short", year: "numeric", timeZone: "UTC" });
const weekday = new Intl.DateTimeFormat("en-GB", { weekday: "short", timeZone: "UTC" });
const dayOfMonth = new Intl.DateTimeFormat("en-GB", { day: "2-digit", timeZone: "UTC" });
const monthLabel = new Intl.DateTimeFormat("en-GB", { month: "short", year: "numeric", timeZone: "UTC" });
const tableNumber = new Intl.NumberFormat("en-IN", { maximumFractionDigits: 2 });

function parseReadingTime(value) {
    const iso = /^(\d{4}-\d{2}-\d{2}T\d{2}:\d{2}:\d{2})(?:\.(\d{1,6}))?(Z|[+-]\d{2}:\d{2})$/.exec(value);
    const wholeSecond = iso ? Date.parse(iso[1] + iso[3]) : NaN;
    if (!Number.isFinite(wholeSecond)) throw new Error("Invalid reading time.");
    const local = wholeSecond + istMs;
    const day = Math.floor(local / dayMs);
    return {
        stamp: BigInt(wholeSecond) * 1000n + BigInt((iso[2] ?? "").padEnd(6, "0")),
        day,
        hour: Math.floor((local - day * dayMs) / hourMs)
    };
}

const dateAt = day => new Date(day * dayMs);
const monthOf = date => date.getUTCFullYear() * 12 + date.getUTCMonth();
function monthAt(index) {
    const date = new Date(0);
    date.setUTCFullYear(Math.floor(index / 12), index % 12, 1);
    return date;
}

function periodFor(range, anchor) {
    const date = dateAt(anchor);
    const month = monthOf(date);
    if (range === "day") return {
        anchor, first: anchor * 24, description: fullDate.format(date),
        labels: Array.from({ length: 24 }, (_, i) => String(i).padStart(2, "0") + ":00")
    };
    if (range === "week") {
        const first = anchor - 6;
        return {
            anchor, first, description: dayLabel.format(dateAt(first)) + " – " + fullDate.format(date),
            labels: Array.from({ length: 7 }, (_, i) => {
                const day = dateAt(first + i);
                return weekday.format(day) + " " + dayOfMonth.format(day);
            })
        };
    }
    if (range === "month") {
        const weeks = Math.ceil((monthAt(month + 1) - monthAt(month)) / dayMs / 7);
        return { anchor, first: month * 5, description: monthLabel.format(date),
            labels: Array.from({ length: weeks }, (_, i) => "Week " + (i + 1)) };
    }
    if (range !== "year") throw new Error("Unknown meter chart range.");
    const first = month - 11;
    const labels = Array.from({ length: 12 }, (_, i) => monthLabel.format(monthAt(first + i)));
    return { anchor, first, description: labels[0] + " – " + labels.at(-1), labels };
}

function bucketFor(range, { day, hour }) {
    if (range === "day") return day * 24 + hour;
    if (range === "week") return day;
    const date = dateAt(day);
    const month = monthOf(date);
    return range === "month" ? month * 5 + Math.floor((date.getUTCDate() - 1) / 7) : month;
}

function milliKwh(value) {
    const units = Math.round(value * 1000);
    if (typeof value !== "number" || !Number.isSafeInteger(units) || units < 0) throw new Error("Invalid consumption.");
    return units;
}

export function createMeterBuckets({ range, anchor, cursor, pinned, values, hasReadings, awaitingFirst = !cursor && !hasReadings }) {
    const initial = periodFor(range, Date.parse(anchor + "T00:00:00Z") / dayMs);
    if (values.length !== initial.labels.length) throw new Error("Invalid meter snapshot.");
    let state = { period: initial, values: values.map(milliKwh), hasReadings, awaitingFirst,
        frontier: cursor ? parseReadingTime(cursor).stamp : null, recent: new Set() };

    return function apply(readings, draw) {
        const ordered = readings.map(reading => {
            const when = parseReadingTime(reading.readAt);
            if (!Number.isInteger(reading.readingId) || reading.readingId <= 0) throw new Error("Invalid reading identity.");
            // The exact timestamp is also a unique identity for this meter if a bigint ID exceeds JS integer precision.
            const id = Number.isSafeInteger(reading.readingId) ? String(reading.readingId) : "at:" + when.stamp;
            return { ...when, id, usage: milliKwh(reading.consumptionKwh) };
        }).sort((a, b) => a.stamp < b.stamp ? -1 : a.stamp > b.stamp ? 1 : 0);

        const next = { ...state, values: state.values.slice(), recent: new Set(state.recent) };
        let changed = false;
        for (const reading of ordered) {
            if ((next.frontier !== null && reading.stamp <= next.frontier) || next.recent.has(reading.id)) continue;
            next.frontier = reading.stamp;
            next.recent.add(reading.id);
            if (next.recent.size > recentLimit) next.recent.delete(next.recent.values().next().value);

            if (pinned && reading.day > next.period.anchor) continue;
            if (!pinned && reading.day !== next.period.anchor && (next.awaitingFirst || reading.day > next.period.anchor)) {
                const period = periodFor(range, reading.day);
                const shifted = Array(period.labels.length).fill(0);
                next.values.forEach((value, index) => {
                    const shiftedIndex = next.period.first + index - period.first;
                    if (shiftedIndex >= 0 && shiftedIndex < shifted.length) shifted[shiftedIndex] = value;
                });
                next.period = period;
                next.values = shifted;
                changed = true;
            }
            next.awaitingFirst = false;
            const index = bucketFor(range, reading) - next.period.first;
            if (index < 0 || index >= next.values.length) continue;
            const total = next.values[index] + reading.usage;
            if (!Number.isSafeInteger(total)) throw new Error("Consumption bucket exceeds supported precision.");
            next.values[index] = total;
            changed ||= reading.usage !== 0 || !next.hasReadings;
            next.hasReadings = true;
        }

        if (changed) draw({ labels: next.period.labels, values: next.values.map(value => value / 1000),
            hasReadings: next.hasReadings, description: next.period.description });
        state = next;
    };
}

function sameValues(a, b) {
    return a.length === b.length && a.every((value, index) => value === b[index]);
}

export function updateLiveChart(root, key, snapshot) {
    const canvas = root.querySelector('[data-live-chart="' + key + '"]');
    if (!canvas || snapshot == null) return;
    const { labels, values, hasReadings, description } = snapshot;
    if (!Array.isArray(labels) || !Array.isArray(values) || labels.length !== values.length ||
        !labels.every(label => typeof label === "string") || !values.every(Number.isFinite) || typeof hasReadings !== "boolean") {
        throw new Error("Invalid consumption chart data.");
    }

    const spec = JSON.parse(canvas.dataset.chart);
    const changed = !sameValues(labels, spec.labels) || !sameValues(values, spec.series[0].values);
    const plot = canvas.parentElement;
    const previousHidden = plot.hidden;
    const chart = globalThis.Chart?.getChart(canvas);
    const table = root.querySelector('[data-live-chart-table="' + key + '"]');
    const empty = root.querySelector('[data-live-chart-empty="' + key + '"]');
    const error = root.querySelector('[data-live-chart-error="' + key + '"]');
    const rows = changed && table ? labels.map((label, i) => {
        const doc = canvas.ownerDocument;
        const row = doc.createElement("tr");
        const title = doc.createElement("th");
        title.scope = "row";
        title.textContent = label;
        const value = doc.createElement("td");
        value.textContent = tableNumber.format(values[i]);
        row.append(title, value);
        return row;
    }) : null;

    const plotData = (nextLabels, nextValues) => {
        chart.data.labels.splice(0, chart.data.labels.length, ...nextLabels);
        const data = chart.data.datasets[0].data;
        data.splice(0, data.length, ...nextValues);
    };
    plot.hidden = !hasReadings;
    if (chart && (changed || previousHidden !== plot.hidden)) {
        try {
            if (changed) plotData(labels, values);
            if (previousHidden && hasReadings) chart.resize();
            chart.update("none");
        } catch (error) {
            if (changed) plotData(spec.labels, spec.series[0].values);
            plot.hidden = previousHidden;
            throw error;
        }
    }
    if (changed) {
        spec.labels = labels;
        spec.series[0].values = values;
        canvas.dataset.chart = JSON.stringify(spec);
    }
    if (rows) table.tBodies[0].replaceChildren(...rows);
    if (table) table.parentElement.hidden = !hasReadings;
    if (empty) empty.hidden = hasReadings;
    if (error) error.hidden = true;
    if (description) {
        const subtitle = root.querySelector("[data-meter-chart-period]");
        if (subtitle) subtitle.textContent = description;
        const title = canvas.dataset.chartTitle + ", " + description;
        canvas.setAttribute("aria-label", title);
        if (table?.caption) table.caption.textContent = title + " (" + spec.unit + ")";
    }
}

export function meterChartUpdates(root, cursor) {
    const section = root.querySelector('[data-meter-chart-range]:not([data-meter-chart-range=""])');
    const canvas = section?.querySelector('[data-live-chart="meter"]');
    if (!canvas) return () => {};
    const spec = JSON.parse(canvas.dataset.chart);
    const apply = createMeterBuckets({
        range: section.dataset.meterChartRange, anchor: section.dataset.meterChartAnchor,
        pinned: section.dataset.meterChartPinned === "true", cursor, values: spec.series[0].values,
        awaitingFirst: section.dataset.meterChartStart === "true",
        hasReadings: !canvas.parentElement.hidden
    });
    return page => apply(page.readings, chart => updateLiveChart(section, "meter", chart));
}
