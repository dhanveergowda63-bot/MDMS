import { useState } from "react";
import Map, { Marker, NavigationControl, Popup } from "react-map-gl/maplibre";
import { setWorkerUrl } from "maplibre-gl";
import maplibreWorkerUrl from "maplibre-gl/dist/maplibre-gl-worker.mjs?url";
import "maplibre-gl/dist/maplibre-gl.css";
import { MapPin } from "lucide-react";
import EmptyState from "../../../shared/components/feedback/EmptyState";
import Skeleton from "../../../shared/components/feedback/Skeleton";
import { useApi } from "../../../shared/hooks/useApi";
import { errorMessage, formatKwh } from "../../../shared/utils/format";
import { getZoneMapStats } from "../services/zoneMapService";
import type { ZoneMapStat } from "../services/zoneMapService";

// OpenFreeMap: free map tiles, no API key or sign-up needed.
// Another style can be set with VITE_MAP_STYLE_URL in web-react/.env.local.
const MAP_STYLE =
  (import.meta.env.VITE_MAP_STYLE_URL as string | undefined) || "https://tiles.openfreemap.org/styles/liberty";

// MapLibre finds its tile worker next to its own file. Vite pre-bundles MapLibre into
// node_modules/.vite/deps, where that worker file does not exist, so the tiles never load.
// Point MapLibre at the worker file directly (works in dev and in production builds).
setWorkerUrl(maplibreWorkerUrl);

// "2026-11" -> "Nov 2026"
const monthName = (month: string) =>
  new Date(`${month}-01T00:00:00`).toLocaleString("en-IN", { month: "short", year: "numeric" });

export default function ZoneMap() {
  const stats = useApi(getZoneMapStats, "ent-zone-map");
  const [selected, setSelected] = useState<ZoneMapStat | null>(null);

  const zones = stats.data?.zones ?? [];
  const month = stats.data ? monthName(stats.data.month) : "";
  // Centre the map on the middle of all zones.
  const center =
    zones.length > 0
      ? {
          latitude: zones.reduce((s, z) => s + z.latitude, 0) / zones.length,
          longitude: zones.reduce((s, z) => s + z.longitude, 0) / zones.length,
        }
      : { latitude: 12.95, longitude: 74.83 };

  return (
    <section className="card">
      <h2 className="card__title">Zones on the map</h2>
      <p className="muted" style={{ marginTop: 0 }}>
        Hover over or click a red marker to see that zone's users, {month || "this month's"} consumption and
        open critical alerts.
      </p>

      {stats.loading ? (
        <Skeleton height={380} radius={8} />
      ) : stats.error ? (
        <EmptyState tone="error" title="Could not load the zones" message={errorMessage(stats.error)} />
      ) : (
        <div className="zone-map">
          <Map
            initialViewState={{ ...center, zoom: 9 }}
            mapStyle={MAP_STYLE}
            cooperativeGestures
            style={{ width: "100%", height: "100%" }}
          >
            <NavigationControl position="top-right" showCompass={false} />

            {zones.map((z) => (
              <Marker
                key={z.id}
                longitude={z.longitude}
                latitude={z.latitude}
                anchor="bottom"
                onClick={(e) => {
                  e.originalEvent.stopPropagation(); // keep the map's own click from closing the popup
                  setSelected(z);
                }}
              >
                <span className="zone-map__pin" title={z.name} onMouseEnter={() => setSelected(z)}>
                  <MapPin size={32} fill="#d93025" color="#a50e0e" />
                </span>
              </Marker>
            ))}

            {selected && (
              <Popup
                longitude={selected.longitude}
                latitude={selected.latitude}
                anchor="bottom"
                offset={36}
                closeOnClick={false}
                onClose={() => setSelected(null)}
              >
                <div className="zone-map__info">
                  <strong>{selected.name}</strong>
                  <span>
                    Users: <strong>{selected.users}</strong>
                  </span>
                  <span>
                    {month} consumption: <strong>{formatKwh(selected.monthKwh, 0)}</strong>
                  </span>
                  <span>
                    Critical alerts: <strong>{selected.criticalAlerts}</strong>
                  </span>
                </div>
              </Popup>
            )}
          </Map>
        </div>
      )}
    </section>
  );
}