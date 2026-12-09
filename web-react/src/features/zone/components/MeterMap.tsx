import { useEffect, useMemo, useRef, useState } from "react";
import type { CSSProperties } from "react";
import { Link } from "react-router-dom";
import { Zap } from "lucide-react";
import { Marker, Popup } from "react-map-gl/maplibre";
import type { MapRef } from "react-map-gl/maplibre";
import Skeleton from "../../../shared/components/feedback/Skeleton";
import Select from "../../../shared/components/forms/Select";
import Button from "../../../shared/components/ui/Button";
import { usePollingApi } from "../../../shared/hooks/usePollingApi";
import { useApi } from "../../../shared/hooks/useApi";
import type { ApiResult } from "../../../shared/hooks/useApi";
import MapSurface from "../../../shared/maps/MapSurface";
import { DEFAULT_MAP_VIEW, mapLatitude, markerBounds } from "../../../shared/maps/geography";
import type { Coordinates } from "../../../shared/maps/geography";
import { errorMessage, formatNumber } from "../../../shared/utils/format";
import { getAllZoneMeters, getMeter } from "../services/meterService";
import { classifyMeter, getMeterLocations, meterMapColors, noMeterAlerts } from "../utils/meterMapStatus";
import type { MeterAlertSummary, MeterMapStatus } from "../utils/meterMapStatus";
import MeterMapPopup from "./MeterMapPopup";
import { useTranslation } from "../../../shared/i18n/useTranslation";
import "./meterMap.css";

const LOCAL_ZOOM = 14;
const meterQuery = { sort: { field: "id", direction: "asc" }, search: "", status: "" } as const;
const statuses = Object.keys(meterMapColors) as MeterMapStatus[];

interface Props {
  zoneId: string;
  zoneCenter?: Coordinates;
  version: number;
  alerts: ApiResult<Map<number, MeterAlertSummary>>;
  onRefresh: () => void;
}

function fitMeters(map: MapRef, points: readonly Coordinates[], zoneCenter?: Coordinates) {
  const bounds = markerBounds(points);
  if (!bounds) {
    const { latitude, longitude, zoom } = DEFAULT_MAP_VIEW;
    map.jumpTo({
      center: zoneCenter ? [zoneCenter.longitude, mapLatitude(zoneCenter.latitude)] : [longitude, latitude],
      zoom: zoneCenter ? 10 : zoom,
      bearing: 0,
      pitch: 0,
    });
  } else if (bounds[0][0] === bounds[1][0] && bounds[0][1] === bounds[1][1]) {
    map.jumpTo({ center: bounds[0], zoom: LOCAL_ZOOM, bearing: 0, pitch: 0 });
  } else {
    map.fitBounds(bounds, { padding: 40, maxZoom: LOCAL_ZOOM, bearing: 0, pitch: 0, duration: 0 });
  }
}

export default function MeterMap({ zoneId, zoneCenter, version, alerts, onRefresh }: Props) {
  const meters = useApi((signal) => getAllZoneMeters(zoneId, meterQuery, signal), `map-meters:${zoneId}:${version}`);
  const [map, setMap] = useState<MapRef | null>(null);
  const { t } = useTranslation();
  const [filter, setFilter] = useState<MeterMapStatus | "">("");
  const [selectedId, setSelectedId] = useState<string | null>(null);
  const fitted = useRef<{ map: MapRef; positions: string } | null>(null);

  const { total, coverage, mapped, unmapped } = useMemo(() => getMeterLocations(meters.data ?? [], zoneId), [meters.data, zoneId]);
  const markers = mapped.map((meter) => {
    const summary = alerts.data && meter.apiId !== undefined ? alerts.data.get(meter.apiId) ?? noMeterAlerts : undefined;
    return { meter, summary, status: classifyMeter(meter.status, summary) };
  });
  const visible = markers.filter(({ status }) => !filter || status === filter);
  const selected = visible.find(({ meter }) => meter.id === selectedId);
  const selectedMeter = usePollingApi(
    (signal) => getMeter(selected!.meter.id, signal),
    selected ? `map-meter:${selected.meter.id}` : null,
    version,
  );
  if (selectedId && !selected) setSelectedId(null);

  useEffect(() => {
    if (!map) return;
    const positions = JSON.stringify(mapped.length ? mapped.map(({ id, longitude, latitude }) => [id, longitude, latitude])
      : [zoneCenter?.longitude, zoneCenter?.latitude]);
    if (fitted.current?.map === map && fitted.current.positions === positions) return;
    fitted.current = { map, positions };
    fitMeters(map, mapped, zoneCenter);
  }, [map, mapped, zoneCenter]);

  const refreshing = meters.loading || alerts.loading;
  const coordinateFieldsMissing = total > 0 && unmapped.length === total &&
    unmapped.every(({ latitude, longitude }) => latitude === undefined && longitude === undefined);

  return (
    <section className="card" aria-labelledby="meter-map-title">
      <div className="mdms-map__heading">
        <div>
          <h2 id="meter-map-title" className="card__title">{t("Meter locations")}</h2>
          <p className="meter-map__subtitle muted">{t("Monitor meter locations and alerts across your zone.")}</p>
        </div>
        <div className="row">
          <Button size="sm" onClick={onRefresh} disabled={refreshing}>{refreshing ? "Refreshing…" : "Refresh map"}</Button>
          <Button size="sm" onClick={() => map && fitMeters(map, visible.map(({ meter }) => meter), zoneCenter)} disabled={!map}>
            {visible.length ? "Fit to meters" : "Reset view"}
          </Button>
        </div>
      </div>

      {meters.data && (
        <div className="meter-map__toolbar">
          <dl className="meter-map__coverage" aria-label={t("Location coverage")}>
            <div><dt>{t("Total meters")}</dt><dd>{formatNumber(total, 0)}</dd></div>
            <div><dt>{t("Mapped")}</dt><dd>{formatNumber(mapped.length, 0)}</dd></div>
            <div><dt>{t("Unmapped")}</dt><dd>{formatNumber(unmapped.length, 0)}</dd></div>
            <div><dt>{t("Coverage")}</dt><dd>{formatNumber(coverage)}%</dd></div>
          </dl>
          {mapped.length > 0 && (
            <div className="meter-map__filter">
              <Select
                label="Map status filter"
                compact
                placeholder="All meters"
                options={statuses.map((status) => ({ value: status, label: status }))}
                value={filter}
                onChange={(event) => setFilter(event.target.value as MeterMapStatus | "")}
              />
              <span className="muted" role="status">
                {t("{shown} of {mapped} mapped shown", {
                  shown: formatNumber(visible.length, 0),
                  mapped: formatNumber(mapped.length, 0),
                })}
              </span>
            </div>
          )}
        </div>
      )}

      {Boolean(meters.error) && <p className="mdms-map__message" role="alert">{t("Could not refresh meter locations.")} {t(errorMessage(meters.error))}</p>}
      {Boolean(alerts.error && !alerts.data) && <p className="mdms-map__message" role="alert">{t("Alert information unavailable. Use Refresh map to try again.")}</p>}
      {coordinateFieldsMissing && <p className="mdms-map__message" role="status">{t("The meter API did not return coordinate fields. Meter coordinates require a compatible API deployment.")}</p>}
      {meters.loading && !meters.data && <Skeleton height={380} radius={8} />}

      {meters.data && (
        <>
          {total === 0 && <p className="mdms-map__message muted">{t("No meters are registered in this zone.")}</p>}
          {total > 0 && !mapped.length && <p className="mdms-map__message muted">{t("Meter locations will appear after installation coordinates are saved.")}</p>}
          {mapped.length > 0 && !visible.length && <p className="mdms-map__message muted">{t("No mapped meters match the selected status.")}</p>}
          <MapSurface ref={setMap} label={t("Zone meter map")} initialViewState={DEFAULT_MAP_VIEW} onClick={() => setSelectedId(null)}>
            {visible.map(({ meter, status }) => {
              const label = `${meter.id} · ${t(status)}`;
              return (
                <Marker key={meter.id} longitude={meter.longitude} latitude={meter.latitude}>
                  <button
                    type="button"
                    className="mdms-map__pin meter-map__pin"
                    style={{ "--meter-pin-color": meterMapColors[status] } as CSSProperties}
                    title={label}
                    aria-label={label}
                    aria-expanded={selected?.meter.id === meter.id}
                    onClick={(event) => {
                      event.stopPropagation();
                      setSelectedId((current) => current === meter.id ? null : meter.id);
                    }}
                  >
                    <Zap size={15} aria-hidden="true" />
                  </button>
                </Marker>
              );
            })}
            {selected && (
              <Popup
                key={selected.meter.id}
                longitude={selected.meter.longitude}
                latitude={selected.meter.latitude}
                maxWidth="300px"
                offset={20}
                closeOnClick={false}
                onClose={() => setSelectedId(null)}
              >
                <MeterMapPopup meter={selectedMeter.data ?? selected.meter} status={selected.status} alerts={selected.summary} alertsLoading={alerts.loading} />
              </Popup>
            )}
          </MapSurface>
        </>
      )}

      {mapped.length > 0 && (
        <ul className="meter-map__legend" aria-label={t("Map status legend")}>
          {statuses.map((status) => (
            <li key={status}><span aria-hidden="true" style={{ backgroundColor: meterMapColors[status] }} />{t(status)}</li>
          ))}
        </ul>
      )}
      {unmapped.length > 0 && (
        <details className="mdms-map__directory">
          <summary>{formatNumber(unmapped.length, 0)} {t(unmapped.length === 1 ? "meter without a location" : "meters without a location")}</summary>
          <p className="mdms-map__message muted">{t("Open a meter in Meter Management and choose Edit to assign its location.")}</p>
          <ul className="meter-map__directory">
            {unmapped.map((meter) => (
              <li key={meter.id}><Link className="link" to={`/zone/meters?q=${encodeURIComponent(meter.id)}`}>{meter.id}</Link> · {meter.ownerName}</li>
            ))}
          </ul>
        </details>
      )}
    </section>
  );
}
