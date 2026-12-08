const defaultStyle = "https://tiles.openfreemap.org/styles/liberty";
const defaultView = { center: [0, 15], zoom: 0.5 };
const vendor = "../vendor/maplibre/6.20.0/";
const fitOptions = { padding: 40, maxZoom: 10, duration: 0 };
const numbers = new Intl.NumberFormat("en-IN");
const monthLabel = new Intl.DateTimeFormat("en-IN", { month: "short", year: "numeric", timeZone: "UTC" });
const mapLatitude = (lat) => Math.max(-85.051129, Math.min(85.051129, lat));

let mapLibrary;
function loadMapLibrary() {
    mapLibrary ??= import(vendor + "maplibre-gl.mjs").then((lib) => {
        lib.setWorkerUrl(new URL(vendor + "maplibre-gl-worker.mjs", import.meta.url).href);
        return lib;
    });
    return mapLibrary;
}

function validPoint(point) {
    return point && Number.isFinite(point.latitude) && Math.abs(point.latitude) <= 90
        && Number.isFinite(point.longitude) && Math.abs(point.longitude) <= 180;
}

function lngLat(point) {
    return [point.longitude, mapLatitude(point.latitude)];
}

function cameraCenter(root) {
    return {
        latitude: root.dataset.centerLatitude ? Number(root.dataset.centerLatitude) : NaN,
        longitude: root.dataset.centerLongitude ? Number(root.dataset.centerLongitude) : NaN,
    };
}

function fitPoints(map, points, singleZoom, fallback = defaultView) {
    if (points.length === 0) {
        map.jumpTo({ ...fallback, bearing: 0, pitch: 0 });
        return;
    }
    const extent = bounds(points);
    if (extent[0][0] === extent[1][0] && extent[0][1] === extent[1][1]) {
        map.jumpTo({ center: extent[0], zoom: singleZoom, bearing: 0, pitch: 0 });
    } else {
        map.fitBounds(extent, { ...fitOptions, maxZoom: singleZoom, bearing: 0, pitch: 0 });
    }
}

function bounds(points) {
    const longitudes = points.map((p) => p.longitude).sort((a, b) => a - b);
    let west = longitudes[0];
    let east = longitudes.at(-1);
    let largestGap = west + 360 - east;
    let south = 90;
    let north = -90;

    points.forEach((point, index) => {
        south = Math.min(south, mapLatitude(point.latitude));
        north = Math.max(north, mapLatitude(point.latitude));
        const gap = longitudes[index + 1] - longitudes[index];
        if (gap > largestGap) {
            largestGap = gap;
            west = longitudes[index + 1];
            east = longitudes[index] + 360;
        }
    });
    return [[west, south], [east, north]];
}

function message(node, text) {
    node.textContent = text;
    node.hidden = !text;
}

async function createMap(root, initial) {
    const status = root.querySelector("[data-map-message]");
    const container = root.querySelector("[data-map-canvas]");
    message(status, "Loading basemap…");
    try {
        const lib = await loadMapLibrary();
        const map = new lib.Map({
            container,
            style: root.dataset.mapStyle || defaultStyle,
            cooperativeGestures: true,
            ...initial,
        });
        map.addControl(new lib.NavigationControl({ showCompass: false }));
        const timeout = setTimeout(() => {
            message(status, "Map tiles are taking too long to load.");
        }, 15000);
        map.once("load", () => {
            clearTimeout(timeout);
            message(status, "");
        });
        map.on("error", () => {
            clearTimeout(timeout);
            message(status, "Some map resources could not load. Check the map provider and browser worker settings.");
        });
        const resize = new ResizeObserver(() => { if (container.clientWidth) map.resize(); });
        resize.observe(container);
        map.once("remove", () => { clearTimeout(timeout); resize.disconnect(); });
        return { lib, map };
    } catch {
        container.hidden = true;
        message(status, "The interactive map could not start. Check browser graphics and map worker support.");
        return null;
    }
}

async function getJson(url) {
    const response = await fetch(url, { headers: { Accept: "application/json" }, cache: "no-store" });
    if (response.redirected) {
        const destination = new URL(response.url);
        if (destination.origin === location.origin && destination.pathname === "/login") {
            location.assign("/login?returnUrl=" + encodeURIComponent(location.pathname + location.search));
        } else if (destination.origin === location.origin && destination.pathname === "/access-denied") {
            location.assign(destination.href);
        }
        throw new Error("Sign in again to continue.");
    }
    if (!response.ok) {
        const problem = await response.json().catch(() => null);
        throw new Error(problem?.detail || "The map data could not be loaded.");
    }
    return response.json();
}

function mapLink(url, label) {
    const link = document.createElement("a");
    link.className = "link";
    link.href = url;
    link.textContent = label;
    return link;
}

function line(parent, text) {
    const item = document.createElement("span");
    item.textContent = text;
    parent.append(item);
    return item;
}

function criticalAlertsLabel(count) {
    return "Unresolved critical alerts: " + (count == null ? "Unavailable" : numbers.format(count));
}

export function zonePopup(zone) {
    const content = document.createElement("div");
    content.className = "mdms-map__info";
    const name = document.createElement("strong");
    name.textContent = zone.point.name;
    content.append(name);
    line(content, `${zone.location} · ${zone.status}`);
    line(content, `Customers: ${numbers.format(zone.totalCustomers)}`);
    line(content, `Meters: ${numbers.format(zone.totalMeters)}`);
    const energy = line(content, "Monthly consumption: Loading…");
    line(content, criticalAlertsLabel(zone.unresolvedCriticalAlerts));
    content.append(mapLink(zone.criticalAlertsUrl, "View unresolved critical alerts"),
        mapLink(zone.detailsUrl, "View zone details"));
    return { content, energy };
}

function enterDashboardMap(root) {
    const container = root.querySelector("[data-map-canvas]");
    const fit = root.querySelector("[data-map-fit]");
    const refresh = root.querySelector("[data-map-refresh]");
    const empty = root.querySelector("[data-map-empty]");
    const zoneMessage = root.querySelector("[data-zone-message]");
    const directory = root.querySelector("[data-map-directory]");
    const list = directory.querySelector("ul");

    const rendered = new Map();
    const statistics = new Map();
    let nextZones = [];
    let engine;
    let starting;
    let popup;
    let selectedId;
    let positions = "";

    function fitZones() {
        fitPoints(engine.map, nextZones.map((zone) => zone.point), 10);
    }

    function closePopup() {
        popup?.remove();
    }

    function select(id, toggle = true) {
        if (toggle && selectedId === id) {
            closePopup();
            return;
        }
        closePopup();
        const { zone, button } = rendered.get(id);
        const { content, energy } = zonePopup(zone);
        const panel = new engine.lib.Popup({ offset: 22, closeOnClick: false, focusAfterOpen: false });
        selectedId = id;
        button.setAttribute("aria-expanded", "true");
        popup = panel.setLngLat(lngLat(zone.point)).setDOMContent(content).addTo(engine.map);
        panel.on("close", () => {
            button.setAttribute("aria-expanded", "false");
            popup = undefined;
            selectedId = undefined;
        });
        panel.getElement().addEventListener("keydown", (event) => {
            if (event.key === "Escape") {
                closePopup();
                button.focus();
            }
        });

        if (!statistics.has(id)) {
            const url = new URL(root.dataset.statisticsUrl, location.href);
            url.searchParams.set("zoneId", id);
            statistics.set(id, getJson(url).catch(() => null));
        }
        statistics.get(id).then((result) => {
            const month = result?.consumption?.month;
            const label = month ? monthLabel.format(new Date(month + "-01T00:00:00Z")) : "Monthly";
            const kwh = result?.consumption?.kwh;
            const value = !result || result.consumptionError ? "Unavailable"
                : kwh == null ? "No readings yet" : numbers.format(kwh) + " kWh";
            energy.textContent = `${label} consumption: ${value}`;
        });
    }

    function renderMarkers() {
        if (!engine) return;
        const ids = new Set(nextZones.map((zone) => zone.point.id));
        const previous = selectedId;
        for (const [id, entry] of rendered) {
            if (ids.has(id)) continue;
            if (selectedId === id) closePopup();
            entry.marker.remove();
            rendered.delete(id);
        }
        for (const zone of nextZones) {
            const { id, name } = zone.point;
            let entry = rendered.get(id);
            if (!entry) {
                const button = document.createElement("button");
                button.type = "button";
                button.className = "mdms-map__pin";
                button.setAttribute("aria-expanded", "false");
                button.innerHTML = '<svg aria-hidden="true" width="18" height="18" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="2"><path d="M20 10c0 5-8 11-8 11S4 15 4 10a8 8 0 1 1 16 0Z"/><circle cx="12" cy="10" r="2.5"/></svg>';
                button.addEventListener("click", (event) => {
                    event.stopPropagation();
                    select(id);
                });
                button.addEventListener("keydown", (event) => {
                    if (event.key === "Escape") closePopup();
                });
                const marker = new engine.lib.Marker({ element: button })
                    .setLngLat(lngLat(zone.point)).addTo(engine.map);
                entry = { button, marker, zone };
                rendered.set(id, entry);
            }
            entry.zone = zone;
            const count = zone.unresolvedCriticalAlerts;
            const label = count > 0 ? `${name} · ${numbers.format(count)} unresolved critical alerts` : name;
            if (count > 0) entry.button.dataset.criticalCount = numbers.format(count);
            else delete entry.button.dataset.criticalCount;
            entry.button.title = label;
            entry.button.setAttribute("aria-label", label);
            entry.marker.setLngLat(lngLat(zone.point));
        }
        if (previous !== undefined && ids.has(previous)) select(previous, false);
    }

    function update(zones, showEmpty) {
        nextZones = [...new Map(zones.filter((zone) => zone.status === "Active" && validPoint(zone.point))
            .map((zone) => [zone.point.id, zone])).values()];
        const nextPosition = JSON.stringify(nextZones.map(({ point }) => [point.id, point.latitude, point.longitude]));
        const hasZones = nextZones.length > 0;
        container.hidden = !hasZones;
        empty.hidden = hasZones || !showEmpty;
        directory.hidden = !hasZones;
        list.replaceChildren(...nextZones.map((zone) => {
            const item = document.createElement("li");
            item.append(mapLink(zone.detailsUrl, zone.point.name));
            return item;
        }));
        if (hasZones && !engine && !starting) {
            starting = createMap(root, defaultView)
                .then((value) => {
                    engine = value;
                    if (!engine) return;
                    engine.map.on("click", closePopup);
                    renderMarkers();
                    fitZones();
                    fit.disabled = nextZones.length === 0;
                }).finally(() => { starting = undefined; });
        } else {
            renderMarkers();
            fit.disabled = !hasZones || !engine;
            if (hasZones && engine && positions !== nextPosition) fitZones();
        }
        positions = nextPosition;
    }

    fit.addEventListener("click", fitZones);
    refresh.addEventListener("click", async () => {
        refresh.disabled = true;
        message(zoneMessage, "Refreshing zones…");
        try {
            const data = await getJson(root.dataset.refreshUrl);
            statistics.clear();
            update(data, true);
            message(zoneMessage, "");
        } catch (error) {
            message(zoneMessage, error.message);
        } finally {
            refresh.disabled = false;
        }
    });

    update(JSON.parse(root.querySelector("[data-map-zones]").textContent), zoneMessage.hidden);
    refresh.disabled = false;
}

const locationPickers = new WeakMap();

export function enterLocationPicker(root) {
    if (locationPickers.has(root)) return locationPickers.get(root);
    const form = root.closest("form");
    const latitude = form.elements.namedItem("Latitude");
    const longitude = form.elements.namedItem("Longitude");
    const readPoint = () => ({ latitude: latitude.valueAsNumber, longitude: longitude.valueAsNumber });
    const zoneCenter = cameraCenter(root);
    const listeners = new AbortController();
    let activeMap;

    root.querySelector("[data-map-confirm]").addEventListener("click", () => {
        root.open = false;
        root.querySelector("summary").focus();
    }, { signal: listeners.signal });
    root.addEventListener("toggle", async () => {
        if (!root.open || root.dataset.started) return;
        root.dataset.started = "true";
        const initial = readPoint();
        const engine = await createMap(root, validPoint(initial) ? { center: lngLat(initial), zoom: 12 }
            : validPoint(zoneCenter) ? { center: lngLat(zoneCenter), zoom: 10 } : defaultView);
        if (!engine) {
            delete root.dataset.started;
            return;
        }
        const { lib, map } = engine;
        if (listeners.signal.aborted) { map.remove(); return; }
        activeMap = map;
        const marker = new lib.Marker({ color: "#b42318", draggable: true });
        function update(recenter) {
            const point = readPoint();
            if (!validPoint(point)) {
                marker.remove();
                return;
            }
            marker.setLngLat(lngLat(point)).addTo(map);
            if (recenter) map.jumpTo({ center: lngLat(point), zoom: Math.max(5, map.getZoom()) });
        }
        function pick(lngLat) {
            latitude.value = lngLat.lat.toFixed(6);
            longitude.value = lngLat.wrap().lng.toFixed(6);
            update(false);
        }
        map.on("click", (event) => pick(event.lngLat));
        marker.on("dragend", () => pick(marker.getLngLat()));
        latitude.addEventListener("input", () => update(true), { signal: listeners.signal });
        longitude.addEventListener("input", () => update(true), { signal: listeners.signal });
        update(false);
    }, { signal: listeners.signal });

    const dispose = () => {
        listeners.abort();
        activeMap?.remove();
        locationPickers.delete(root);
    };
    locationPickers.set(root, dispose);
    return dispose;
}

export function meterPopup(meter) {
    const content = document.createElement("div");
    content.className = "mdms-map__info";
    const title = document.createElement("strong");
    title.textContent = meter.meterNumber;
    content.append(title);
    line(content, meter.owner);
    line(content, meter.address).className = "muted";
    const metrics = document.createElement("dl");
    metrics.className = "mdms-map__metrics";
    content.append(metrics);

    function metric(label, value, hint) {
        const term = document.createElement("dt");
        const definition = document.createElement("dd");
        term.textContent = label;
        definition.textContent = value;
        if (hint) line(definition, hint).className = "meter-map__hint muted";
        metrics.append(term, definition);
    }

    metric("Zone", meter.zone);
    metric("Tariff", meter.tariff);
    metric("Meter status", meter.meterStatus);
    metric("Map status", meter.mapStatus);
    metric("Installed on", meter.installedOn);
    metric("Last register reading", meter.lastReading, meter.lastReadingAt);
    if (meter.openCritical == null) {
        line(content, "Alert information unavailable.").className = "muted";
    } else {
        metric("Unresolved critical alerts", numbers.format(meter.openCritical + meter.acknowledgedCritical),
            numbers.format(meter.openCritical) + " open · " + numbers.format(meter.acknowledgedCritical) + " acknowledged");
        metric("Unresolved warning alerts", numbers.format(meter.warnings));
    }
    if (meter.latestAlert) {
        const alert = meter.latestAlert;
        const heading = document.createElement("strong");
        heading.textContent = "Latest unresolved alert";
        content.append(heading);
        line(content, alert.message);
        line(content, [alert.severity, alert.status, alert.createdAt].join(" · ")).className = "muted";
    }
    content.append(mapLink(meter.criticalAlertsUrl, "View unresolved critical alerts"),
        mapLink(meter.detailsUrl, "View meter details"));
    return content;
}

export function unmappedMeterItem(meter) {
    const item = document.createElement("li");
    item.append(mapLink(meter.detailsUrl, meter.meterNumber), document.createTextNode(" · " + meter.owner + " · "),
        mapLink(meter.criticalAlertsUrl, criticalAlertsLabel(meter.unresolvedCriticalAlerts)));
    return item;
}

function enterMeterMap(root) {
    const find = (selector) => root.querySelector(selector);
    const filter = find("[data-meter-filter]");
    const refreshButton = find("[data-map-refresh]");
    const fitButton = find("[data-map-fit]");
    const directory = find("[data-map-directory]");
    const loading = find("[data-meter-message]");
    const center = cameraCenter(root);
    const fallback = validPoint(center) ? { center: lngLat(center), zoom: 10 } : defaultView;
    let markers = [];
    let pins = [];
    let engine;
    let popup;
    let selectedId;
    let positions;

    const visible = () => markers.filter((meter) => !filter.value || meter.mapStatus === filter.value);
    const closePopup = () => popup?.remove();

    function openPopup(meter, pin) {
        const wasSelected = selectedId === meter.id;
        closePopup();
        if (wasSelected) return;
        selectedId = meter.id;
        pin.setAttribute("aria-expanded", "true");
        popup = new engine.lib.Popup({ maxWidth: "300px", offset: 20, closeOnClick: false, focusAfterOpen: false })
            .setLngLat(lngLat(meter)).setDOMContent(meterPopup(meter)).addTo(engine.map);
        popup.on("close", () => {
            pin.setAttribute("aria-expanded", "false");
            popup = undefined;
            selectedId = undefined;
        });
        popup.getElement().addEventListener("keydown", (event) => {
            if (event.key === "Escape") { closePopup(); pin.focus(); }
        });
    }

    function render() {
        const showing = visible();
        find("[data-meter-visible]").textContent = numbers.format(showing.length) + " of " + numbers.format(markers.length) + " mapped shown";
        fitButton.textContent = showing.length ? "Fit to meters" : "Reset view";
        const total = markers.length + directory.querySelectorAll("li").length;
        message(find("[data-meter-empty]"), total === 0 ? "No meters are registered in this zone."
            : markers.length === 0 ? "Meter locations will appear after installation coordinates are saved."
                : showing.length === 0 ? "No mapped meters match the selected status." : "");
        if (!engine) return;
        closePopup();
        pins.forEach((pin) => pin.remove());
        pins = showing.map((meter) => {
            const pin = document.createElement("button");
            pin.type = "button";
            pin.className = "mdms-map__pin meter-map__pin meter-map--" + meter.mapStatus.toLowerCase();
            pin.title = meter.meterNumber + " · " + meter.mapStatus;
            pin.setAttribute("aria-label", pin.title);
            pin.setAttribute("aria-expanded", "false");
            pin.innerHTML = '<svg aria-hidden="true" width="16" height="16" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="2"><path d="m13 2-9 12h7l-1 8 10-12h-7l1-8Z"/></svg>';
            pin.addEventListener("click", (event) => { event.stopPropagation(); openPopup(meter, pin); });
            pin.addEventListener("keydown", (event) => { if (event.key === "Escape") closePopup(); });
            return new engine.lib.Marker({ element: pin }).setLngLat(lngLat(meter)).addTo(engine.map);
        });
    }

    async function refresh(snapshot) {
        refreshButton.disabled = true;
        message(loading, positions === undefined ? "Loading meter locations…" : "Refreshing meter locations…");
        try {
            const data = snapshot ?? await getJson(root.dataset.refreshUrl);
            markers = data.markers.filter(validPoint);
            const total = markers.length + data.unmapped.length;
            find("[data-meter-total]").textContent = numbers.format(total);
            find("[data-meter-mapped]").textContent = numbers.format(markers.length);
            find("[data-meter-unmapped]").textContent = numbers.format(data.unmapped.length);
            find("[data-meter-coverage]").textContent = numbers.format(total ? Math.round(markers.length / total * 1000) / 10 : 0) + "%";
            find("[data-meter-toolbar]").hidden = false;
            find("[data-meter-filter-row]").hidden = markers.length === 0;
            find("[data-meter-legend]").hidden = markers.length === 0;
            find("[data-meter-alert-error]").hidden = data.alertsAvailable;
            directory.hidden = data.unmapped.length === 0;
            directory.querySelector("summary").textContent = numbers.format(data.unmapped.length) + (data.unmapped.length === 1 ? " meter without a location" : " meters without a location");
            directory.querySelector("ul").replaceChildren(...data.unmapped.map(unmappedMeterItem));
            if (!engine) {
                find("[data-map-canvas]").hidden = false;
                engine = await createMap(root, fallback);
                if (engine) engine.map.on("click", closePopup);
            }
            fitButton.disabled = !engine;
            render();
            const nextPositions = JSON.stringify(markers.map((meter) => [meter.id, meter.latitude, meter.longitude]));
            if (engine && positions !== nextPositions) fitPoints(engine.map, markers, 14, fallback);
            positions = engine ? nextPositions : undefined;
            message(loading, "");
        } catch (error) {
            message(loading, "Could not refresh meter locations. " + error.message);
        } finally {
            refreshButton.disabled = false;
        }
    }

    refreshButton.addEventListener("click", () => refresh());
    fitButton.addEventListener("click", () => fitPoints(engine.map, visible(), 14, fallback));
    filter.addEventListener("change", render);
    const snapshot = JSON.parse(find("[data-meter-snapshot]").textContent);
    if (snapshot) refresh(snapshot);
    else refreshButton.disabled = false;
}

document.querySelectorAll("[data-zone-map]").forEach(enterDashboardMap);
document.querySelectorAll("[data-meter-map]").forEach(enterMeterMap);
document.querySelectorAll("[data-location-picker]").forEach(enterLocationPicker);
