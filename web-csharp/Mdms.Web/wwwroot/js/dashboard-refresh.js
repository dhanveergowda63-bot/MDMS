import { createReadingPoll, getRefreshJson, startPolling } from "./dashboard-polling.js";
import { meterChartUpdates, updateLiveChart } from "./live-charts.js";

const numbers = new Intl.NumberFormat("en-IN", { maximumFractionDigits: 1 });
const register = new Intl.NumberFormat("en-IN", { maximumFractionDigits: 2 });
const dates = new Intl.DateTimeFormat("en-GB", {
    timeZone: "Asia/Kolkata", day: "2-digit", month: "short", year: "numeric",
    hour: "2-digit", minute: "2-digit", second: "2-digit", hourCycle: "h23"
});

function formattedTime(value, seconds = false) {
    const parts = Object.fromEntries(dates.formatToParts(new Date(value)).map(part => [part.type, part.value]));
    return `${parts.day} ${parts.month} ${parts.year}, ${parts.hour}:${parts.minute}${seconds ? ":" + parts.second : ""}`;
}

function text(element, value) {
    if (element && element.textContent !== value) element.textContent = value;
}

function setCard(root, key, value, hint, tone) {
    const card = root.querySelector(`[data-dashboard-card="${key}"]`);
    if (!card) return;
    const number = value == null ? "—" : numbers.format(value);
    const valueNode = card.querySelector(".stat-card__value");
    const link = valueNode.querySelector("a");
    text(link ?? valueNode, number);
    if (link) link.setAttribute("aria-label", `${card.querySelector(".stat-card__label").textContent}: ${number}. View alerts`);
    if (hint !== undefined) {
        const hintNode = card.querySelector(".stat-card__hint");
        text(hintNode, hint ?? "");
        hintNode.hidden = !hint;
    }
    if (tone && !card.classList.contains("stat-card--" + tone)) {
        card.className = "stat-card stat-card--" + tone;
    }
}

function recentAlerts(root, alerts) {
    const list = root.querySelector("[data-recent-critical]");
    if (!list || !Array.isArray(alerts)) return;
    const rows = Array.from(list.children);
    if (rows.length !== alerts.length || alerts.some((a, index) => {
        const row = rows[index];
        return row.dataset.alertId !== String(a.id) || row.querySelector("[data-alert-type]").textContent !== a.type ||
            row.querySelector("[data-alert-detail]").textContent !== a.detail;
    })) {
        list.replaceChildren(...alerts.map(a => {
            const item = document.createElement("li");
            item.className = "list__item list__item--stack";
            item.dataset.alertId = a.id;
            const title = document.createElement("span");
            const badge = document.createElement("span");
            badge.className = "badge badge--danger";
            text(badge, "Critical");
            const type = document.createElement("strong");
            type.dataset.alertType = "";
            text(type, a.type);
            title.append(badge, " ", type);
            const detail = document.createElement("span");
            detail.className = "muted";
            detail.dataset.alertDetail = "";
            text(detail, a.detail);
            item.append(title, detail);
            return item;
        }));
    }
    list.hidden = alerts.length === 0;
    root.querySelector("[data-recent-critical-empty]").hidden = alerts.length !== 0;
    root.querySelector("[data-recent-critical-error]").hidden = true;
}

export function applyEnterprise(root, summary, requestedAt) {
    updateLiveChart(root, "enterprise", summary.consumptionChart);
    setCard(root, "zones", summary.totalZones, summary.activeZones == null ? undefined : numbers.format(summary.activeZones) + " active");
    setCard(root, "meters", summary.totalMeters, summary.activeMeters == null ? undefined : numbers.format(summary.activeMeters) + " active");
    setCard(root, "critical", summary.criticalAlerts, summary.unresolvedAlerts == null ? "Open or acknowledged" :
        numbers.format(summary.unresolvedAlerts) + " unresolved across all severities", summary.criticalAlerts > 0 ? "danger" : "neutral");

    const counts = summary.unresolvedCriticalByZone;
    if (counts) {
        root.querySelectorAll("[data-zone-critical]").forEach(cell => {
            const count = counts[cell.dataset.zoneCritical];
            if (count == null) return;
            const link = cell.querySelector("a");
            text(link, numbers.format(count));
            link.setAttribute("aria-label", `View ${count} unresolved critical alerts for ${cell.dataset.zoneName}`);
            link.hidden = false;
            cell.querySelector("span").hidden = true;
        });
        root.querySelector("[data-zone-map]")?.dispatchEvent(new CustomEvent("mdms:zone-rollup", {
            detail: { counts, requestedAt }
        }));
    }
    recentAlerts(root, summary.recentCritical);
}

export function applyZone(root, summary, requestedAt) {
    updateLiveChart(root, "zone", summary.consumptionChart);
    setCard(root, "active", summary.activeMeters, "of " + numbers.format(summary.totalMeters) + " meters in the zone");
    const current = summary.thisMonthAvgKwhPerMeter;
    const baseline = summary.baselineAvgKwhPerMeter;
    const usage = summary.changePercent;
    const card = root.querySelector('[data-dashboard-card="usage"]');
    text(card?.querySelector(".stat-card__value"), usage == null ? "—" : numbers.format(usage) + "%");
    if (card) {
        const hint = card.querySelector(".stat-card__hint");
        const comparison = current == null || baseline == null ? "" :
            `${numbers.format(current)} kWh per meter/day this month vs ${numbers.format(baseline)} before`;
        text(hint, comparison);
        hint.hidden = !comparison;
        card.classList.toggle("stat-card--warning", usage > 10);
        card.classList.toggle("stat-card--energy", !(usage > 10));
    }
    setCard(root, "pending", summary.pendingAlerts, "Open or acknowledged", summary.pendingAlerts > 0 ? "warning" : "neutral");
    if (summary.criticalAlerts != null) {
        const affected = summary.metersWithCriticalAlerts;
        setCard(root, "critical", summary.criticalAlerts,
            affected == null ? undefined : numbers.format(affected) + (affected === 1 ? " affected meter" : " affected meters"),
            summary.criticalAlerts > 0 ? "danger" : "neutral");
    }
    if (summary.meterAlerts) {
        root.querySelector("[data-meter-map]")?.dispatchEvent(new CustomEvent("mdms:meter-rollup", {
            detail: { alerts: summary.meterAlerts, requestedAt }
        }));
    }
}

function applyReadings(root, page, updateChart) {
    const latest = page.readings.at(-1);
    if (!latest) return;
    const readingTime = formattedTime(latest.readAt);
    const value = register.format(latest.registerKwh) + " kWh";
    // A rendering failure must reach createReadingPoll before it commits nextCursor.
    updateChart(page);
    root.querySelectorAll(`[data-latest-register=""], [data-latest-register="${page.meterId}"]`)
        .forEach(node => text(node, value));
    root.querySelectorAll("[data-latest-read-at]").forEach(node => text(node, readingTime));
    root.dispatchEvent(new CustomEvent("mdms:readings", { detail: page }));
}

function initialize(indicator) {
    const root = indicator.closest("main");
    const url = new URL(indicator.dataset.refreshUrl, location.href);
    if (!root || url.origin !== location.origin) return;
    const stateNode = indicator.querySelector("[data-sync-state]");
    const timeNode = indicator.querySelector("[data-sync-time]");
    const reload = indicator.querySelector("[data-sync-reload]");
    const kind = indicator.dataset.refreshKind;
    const updateChart = kind === "meter" ? meterChartUpdates(root, indicator.dataset.cursor) : null;
    const run = kind === "meter"
        ? createReadingPoll(Number(indicator.dataset.meterId), indicator.dataset.cursor, (cursor, signal) => {
            const next = new URL(url);
            if (cursor !== null) next.searchParams.set("cursor", cursor);
            return getRefreshJson(next, signal);
        }, page => applyReadings(root, page, updateChart))
        : async (signal, assertCurrent) => {
            const requestedAt = performance.now();
            const summary = await getRefreshJson(url, signal);
            assertCurrent();
            const counts = kind === "enterprise"
                ? [summary?.totalZones, summary?.totalMeters, summary?.criticalAlerts]
                : [summary?.totalMeters, summary?.activeMeters, summary?.pendingAlerts];
            if (!counts.every(Number.isInteger) || !Number.isFinite(Date.parse(summary?.serverTime)))
                throw new Error("Invalid dashboard refresh response.");
            if (kind === "enterprise") applyEnterprise(root, summary, requestedAt);
            else applyZone(root, summary, requestedAt);
            return summary.serverTime;
        };

    startPolling(indicator, {
        run,
        initialState: timeNode.dateTime ? "Live" : "Reconnecting",
        state(message, showReload = false) {
            text(stateNode, message);
            reload.hidden = !showReload;
        },
        synced(value) {
            text(timeNode, formattedTime(value, true));
            timeNode.dateTime = value;
        }
    });
}

document.querySelectorAll("[data-dashboard-sync]").forEach(initialize);
