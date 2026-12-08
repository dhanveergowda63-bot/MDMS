import assert from "node:assert/strict";
import { after, test } from "node:test";

class Element {
    children = [];
    textContent = "";

    append(...children) {
        this.children.push(...children);
    }
}

globalThis.document = {
    createElement: () => new Element(),
    createTextNode: (textContent) => ({ textContent }),
    querySelectorAll: () => [],
};
after(() => delete globalThis.document);

const { zonePopup, meterPopup, unmappedMeterItem } = await import("../Mdms.Web/wwwroot/js/maps.js");

function descendants(element) {
    return [element, ...(element.children ?? []).flatMap(descendants)];
}

test("enterprise zone popup shows the API count alongside the original zone details", () => {
    const zone = {
        point: { id: 7, name: "North" },
        location: "Fixture",
        status: "Active",
        totalCustomers: 3,
        totalMeters: 5,
        detailsUrl: "/enterprise/zones/7",
        criticalAlertsUrl: "/enterprise/alerts?severity=Critical&status=Unresolved&zoneId=7",
    };
    for (const [count, label] of [[3, "3"], [0, "0"], [null, "Unavailable"]]) {
        const { content, energy } = zonePopup({ ...zone, unresolvedCriticalAlerts: count });
        const elements = descendants(content);
        assert.ok(elements.some((element) => element.textContent === "Unresolved critical alerts: " + label));
        assert.ok(elements.some((element) => element.href === zone.criticalAlertsUrl));
        assert.ok(elements.some((element) => element.href === zone.detailsUrl));
        assert.ok(elements.some((element) => element.textContent === "Meters: 5"));
        assert.match(energy.textContent, /consumption/i);
    }
});

test("meter popup combines Open and Acknowledged counts and links to the exact meter", () => {
    const meter = {
        meterNumber: "M-126",
        detailsUrl: "/zone/meters/126",
        criticalAlertsUrl: "/zone/alerts?severity=Critical&status=Unresolved&meterId=126",
        openCritical: 2,
        acknowledgedCritical: 1,
        warnings: 1,
    };
    const elements = descendants(meterPopup(meter));
    assert.ok(elements.some((element) => element.textContent === "3"));
    assert.ok(elements.some((element) => element.textContent === "2 open · 1 acknowledged"));
    assert.ok(elements.some((element) => element.href === meter.criticalAlertsUrl));
    assert.ok(elements.some((element) => element.href === meter.detailsUrl));
    const unavailable = descendants(meterPopup({ ...meter, openCritical: null, acknowledgedCritical: null }));
    assert.ok(unavailable.some((element) => element.textContent === "Alert information unavailable."));
});

test("unmapped meter keeps the installation link and distinguishes zero from unavailable", () => {
    const meter = {
        meterNumber: "M-127",
        owner: "Fixture owner",
        detailsUrl: "/zone/meters/127/edit",
        criticalAlertsUrl: "/zone/alerts?severity=Critical&status=Unresolved&meterId=127",
    };
    for (const [count, label] of [[2, "2"], [0, "0"], [null, "Unavailable"]]) {
        const elements = descendants(unmappedMeterItem({ ...meter, unresolvedCriticalAlerts: count }));
        assert.ok(elements.some((element) => element.href === meter.detailsUrl));
        assert.ok(elements.some((element) => element.href === meter.criticalAlertsUrl &&
            element.textContent === "Unresolved critical alerts: " + label));
    }
});
