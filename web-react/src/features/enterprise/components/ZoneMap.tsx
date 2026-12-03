import { useState } from "react";
import { APIProvider, AdvancedMarker, InfoWindow, Map, Pin } from "@vis.gl/react-google-maps";
import { MapPin } from "lucide-react";
import EmptyState from "../../../shared/components/feedback/EmptyState";
import Skeleton from "../../../shared/components/feedback/Skeleton";
import { useApi } from "../../../shared/hooks/useApi";
import { errorMessage, formatKwh } from "../../../shared/utils/format";
import { getZoneMapStats } from "../services/zoneMapService";
import type { ZoneMapStat } from "../services/zoneMapService";

// From web-react/.env.local (never committed).
const API_KEY = import.meta.env.VITE_GOOGLE_MAPS_API_KEY as string | undefined;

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
          lat: zones.reduce((s, z) => s + z.latitude, 0) / zones.length,
          lng: zones.reduce((s, z) => s + z.longitude, 0) / zones.length,
        }
      : { lat: 12.95, lng: 74.83 };

  return (
    <section className="card">
      <h2 className="card__title">Zones on the map</h2>
      <p className="muted" style={{ marginTop: 0 }}>
        Hover over or click a red marker to see that zone's users, {month || "this month's"} consumption and
        open critical alerts.
      </p>

      {!API_KEY ? (
        <EmptyState
          icon={<MapPin size={28} />}
          title="Map not configured"
          message="Add VITE_GOOGLE_MAPS_API_KEY to web-react/.env.local, then restart npm run dev."
        />
      ) : stats.loading ? (
        <Skeleton height={380} radius={8} />
      ) : stats.error ? (
        <EmptyState tone="error" title="Could not load the zones" message={errorMessage(stats.error)} />
      ) : (
        <div className="zone-map">
          <APIProvider apiKey={API_KEY}>
            <Map
              mapId="DEMO_MAP_ID"
              defaultCenter={center}
              defaultZoom={10}
              gestureHandling="cooperative"
              style={{ width: "100%", height: "100%" }}
            >
              {zones.map((z) => (
                <AdvancedMarker
                  key={z.id}
                  position={{ lat: z.latitude, lng: z.longitude }}
                  title={z.name}
                  onMouseEnter={() => setSelected(z)}
                  onClick={() => setSelected(z)}
                >
                  <Pin background="#d93025" borderColor="#a50e0e" glyphColor="#ffffff" />
                </AdvancedMarker>
              ))}

              {selected && (
                <InfoWindow
                  position={{ lat: selected.latitude, lng: selected.longitude }}
                  pixelOffset={[0, -40]}
                  onCloseClick={() => setSelected(null)}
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
                </InfoWindow>
              )}
            </Map>
          </APIProvider>
        </div>
      )}
    </section>
  );
}