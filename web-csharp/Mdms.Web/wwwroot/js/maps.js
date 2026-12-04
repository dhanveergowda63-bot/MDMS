const defaultStyle = "https://tiles.openfreemap.org/styles/liberty";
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
        throw new Error("Sign in with an Enterprise account to continue.");
    }
    if (!response.ok) {
        const problem = await response.json().catch(() => null);
        throw new Error(problem?.detail || "The map data could not be loaded.");
    }
    return response.json();
}

function detailLink(zone, label) {
    const link = document.createElement("a");
    link.className = "link";
    link.href = zone.detailsUrl;
    link.textContent = label;
    return link;
}

function line(parent, text) {
    const item = document.createElement("span");
    item.textContent = text;
    parent.append(item);
    return item;
}

function popupContent(zone) {
    const content = document.createElement("div");
    content.className = "mdms-map__info";
    const name = document.createElement("strong");
    name.textContent = zone.point.name;
    content.append(name);
    line(content, `${zone.location} · ${zone.status}`);
    line(content, `Customers: ${numbers.format(zone.totalCustomers)}`);
    line(content, `Meters: ${numbers.format(zone.totalMeters)}`);
    const energy = line(content, "Monthly consumption: Loading…");
    const alerts = line(content, "Open critical alerts: Loading…");
    content.append(detailLink(zone, "View zone details"));
    return { content, energy, alerts };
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
        const { content, energy, alerts } = popupContent(zone);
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
            const count = result?.openCriticalAlerts;
            alerts.textContent = "Open critical alerts: " + (count == null ? "Unavailable" : numbers.format(count));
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
            entry.button.title = name;
            entry.button.setAttribute("aria-label", name);
            entry.marker.setLngLat(lngLat(zone.point));
        }
        if (previous !== undefined && ids.has(previous)) select(previous, false);
    }

    function update(zones, showEmpty) {
        nextZones = [...new Map(zones.filter((zone) => zone.status === "Active" && validPoint(zone.point))
            .map((zone) => [zone.point.id, zone])).values()];
        const hasZones = nextZones.length > 0;
        container.hidden = !hasZones;
        empty.hidden = hasZones || !showEmpty;
        directory.hidden = !hasZones;
        list.replaceChildren(...nextZones.map((zone) => {
            const item = document.createElement("li");
            item.append(detailLink(zone, zone.point.name));
            return item;
        }));
        if (hasZones && !engine && !starting) {
            starting = createMap(root, { bounds: bounds(nextZones.map((zone) => zone.point)), fitBoundsOptions: fitOptions })
                .then((value) => {
                    engine = value;
                    if (!engine) return;
                    engine.map.on("click", closePopup);
                    renderMarkers();
                    fit.disabled = nextZones.length === 0;
                }).finally(() => { starting = undefined; });
        } else {
            renderMarkers();
            fit.disabled = !hasZones || !engine;
        }
    }

    fit.addEventListener("click", () => engine.map.fitBounds(bounds(nextZones.map((zone) => zone.point)), fitOptions));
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

function enterLocationPicker(root) {
    const form = root.closest("form");
    const latitude = form.elements.namedItem("Latitude");
    const longitude = form.elements.namedItem("Longitude");
    const readPoint = () => ({ latitude: latitude.valueAsNumber, longitude: longitude.valueAsNumber });

    root.querySelector("[data-map-confirm]").addEventListener("click", () => {
        root.open = false;
        root.querySelector("summary").focus();
    });
    root.addEventListener("toggle", async () => {
        if (!root.open || root.dataset.started) return;
        root.dataset.started = "true";
        const initial = readPoint();
        const engine = await createMap(root, validPoint(initial) ? { center: lngLat(initial), zoom: 9 } : { zoom: 0 });
        if (!engine) {
            delete root.dataset.started;
            return;
        }
        const { lib, map } = engine;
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
        latitude.addEventListener("input", () => update(true));
        longitude.addEventListener("input", () => update(true));
        update(false);
    });
}

document.querySelectorAll("[data-zone-map]").forEach(enterDashboardMap);
document.querySelectorAll("[data-location-picker]").forEach(enterLocationPicker);
