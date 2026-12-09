import { useEffect, useMemo, useRef, useState } from "react";
import { Link } from "react-router-dom";
import { Bell, MapPin } from "lucide-react";
import { Marker, Popup } from "react-map-gl/maplibre";
import type { MapRef } from "react-map-gl/maplibre";
import Button from "../../../shared/components/ui/Button";
import EmptyState from "../../../shared/components/feedback/EmptyState";
import Skeleton from "../../../shared/components/feedback/Skeleton";
import { usePollingApi } from "../../../shared/hooks/usePollingApi";
import type { ApiResult } from "../../../shared/hooks/useApi";
import MapSurface from "../../../shared/maps/MapSurface";
import { DEFAULT_MAP_VIEW, markerBounds } from "../../../shared/maps/geography";
import type { Zone } from "../../../shared/types/models";
import { errorMessage } from "../../../shared/utils/format";
import { getZoneMarkers, getZoneMonthlyConsumption } from "../services/zoneMapService";
import type { ZoneMarker } from "../services/zoneMapService";
import ZoneMapPopup from "./ZoneMapPopup";
import { useTranslation } from "../../../shared/i18n/useTranslation";

const ZONE_ZOOM = 10;

interface Props {
  zones: ApiResult<{ zones: Zone[] }>;
  alerts: ApiResult<Map<string, number>>;
  onRefresh: () => void;
}

function fitZones(map: MapRef, zones: ZoneMarker[]) {
  const bounds = markerBounds(zones);
  if (!bounds) {
    const { longitude, latitude, zoom, bearing, pitch } = DEFAULT_MAP_VIEW;
    map.jumpTo({ center: [longitude, latitude], zoom, bearing, pitch });
  } else if (bounds[0][0] === bounds[1][0] && bounds[0][1] === bounds[1][1]) {
    map.jumpTo({ center: bounds[0], zoom: ZONE_ZOOM, bearing: 0, pitch: 0 });
  } else {
    map.fitBounds(bounds, { padding: 40, maxZoom: ZONE_ZOOM, pitch: 0, duration: 0 });
  }
}

export default function ZoneMap({ zones, alerts, onRefresh }: Props) {
  const [map, setMap] = useState<MapRef | null>(null);
  const { t } = useTranslation();
  const fitted = useRef<{ map: MapRef; positions: string } | null>(null);
  const hoverTimeout = useRef<number | undefined>(undefined);
  const [selection, select] = useState<{ id: string; pinned: boolean } | null>(null);
  const records = zones.data?.zones;
  const markers = useMemo(() => getZoneMarkers(records ?? []), [records]);
  const selected = markers.find((zone) => zone.id === selection?.id);
  const consumption = usePollingApi(
    (signal) => getZoneMonthlyConsumption(selected!.id, signal),
    selected && selected.totalMeters > 0 ? selected.id : null,
  );
  const activeCount = records?.filter((zone) => zone.status === "Active").length ?? 0;
  const missingCoordinates = activeCount - markers.length;
  if (selection && !selected) select(null);

  useEffect(() => {
    if (!map) return;
    const positions = JSON.stringify(markers.map(({ id, longitude, latitude }) => [id, longitude, latitude]));
    if (fitted.current?.map === map && fitted.current.positions === positions) return;
    fitted.current = { map, positions };
    fitZones(map, markers);
  }, [map, markers]);

  useEffect(() => () => window.clearTimeout(hoverTimeout.current), []);

  function closePopup() {
    window.clearTimeout(hoverTimeout.current);
    select(null);
  }

  function endHover(id: string) {
    window.clearTimeout(hoverTimeout.current);
    // Give the pointer time to cross from the marker into the popup.
    hoverTimeout.current = window.setTimeout(() => {
      select((current) => current?.id === id && !current.pinned ? null : current);
    }, 250);
  }

  return (
    <section className="card">
      <div className="mdms-map__heading">
        <h2 className="card__title">{t("Zones on the map")}</h2>
        <div className="row">
          <Button size="sm" onClick={onRefresh} disabled={zones.loading}>{zones.loading ? "Refreshing…" : "Refresh zones"}</Button>
          <Button size="sm" onClick={() => map && fitZones(map, markers)} disabled={!markers.length || !map}>Fit to zones</Button>
        </div>
      </div>
      {Boolean(zones.error) && <p className="mdms-map__message" role="alert">{t("Could not load zones.")} {t(errorMessage(zones.error))}</p>}
      {zones.loading && !zones.data && <Skeleton height={380} radius={8} />}
      {(!zones.loading || zones.data) && (
        <MapSurface
          ref={setMap}
          label={t("Enterprise zone map")}
          initialViewState={DEFAULT_MAP_VIEW}
          onClick={closePopup}
        >
          {markers.map((zone) => (
            <Marker key={zone.id} longitude={zone.longitude} latitude={zone.latitude}>
              <button
                type="button"
                className="mdms-map__pin"
                aria-label={alerts.data?.get(zone.id)
                  ? `${zone.name} · ${t("Unresolved critical alerts")}: ${alerts.data.get(zone.id)}`
                  : zone.name}
                aria-expanded={selected?.id === zone.id}
                onPointerEnter={(event) => {
                  if (event.pointerType !== "mouse") return;
                  window.clearTimeout(hoverTimeout.current);
                  select((current) => current?.pinned ? current : { id: zone.id, pinned: false });
                }}
                onPointerLeave={() => endHover(zone.id)}
                onClick={(event) => {
                  event.stopPropagation();
                  window.clearTimeout(hoverTimeout.current);
                  select((current) => current?.id === zone.id && current.pinned ? null : { id: zone.id, pinned: true });
                }}
              >
                {alerts.data?.get(zone.id) ? <Bell size={18} aria-hidden="true" /> : <MapPin size={18} aria-hidden="true" />}
              </button>
            </Marker>
          ))}
          {selected && (
            <Popup
              key={selected.id}
              longitude={selected.longitude}
              latitude={selected.latitude}
              offset={24}
              maxWidth="260px"
              closeOnClick={false}
              focusAfterOpen={false}
              onClose={closePopup}
            >
              <div
                onPointerEnter={() => window.clearTimeout(hoverTimeout.current)}
                onPointerLeave={() => endHover(selected.id)}
              >
                <ZoneMapPopup zone={selected} consumption={consumption} alerts={alerts} />
              </div>
            </Popup>
          )}
        </MapSurface>
      )}
      {zones.data && !markers.length && (
        <EmptyState title="No zones to display" message="Active zones with valid coordinates will appear here." />
      )}
      {missingCoordinates > 0 && (
        <p className="mdms-map__message muted" role="status">
          {t(
            missingCoordinates === 1
              ? "{count} active zone has missing or invalid coordinates."
              : "{count} active zones have missing or invalid coordinates.",
            { count: missingCoordinates },
          )}
        </p>
      )}
      {markers.length > 0 && (
        <details className="mdms-map__directory">
          <summary>{t("Zone links")}</summary>
          <ul>
            {markers.map((zone) => <li key={zone.id}><Link className="link" to={`/enterprise/zones/${zone.id}`}>{zone.name}</Link></li>)}
          </ul>
        </details>
      )}
    </section>
  );
}
