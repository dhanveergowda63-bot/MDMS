import { useEffect, useRef, useState } from "react";
import { Marker } from "react-map-gl/maplibre";
import type { MapRef } from "react-map-gl/maplibre";
import MapSurface from "./MapSurface";
import { DEFAULT_MAP_VIEW, hasCoordinates, mapLatitude } from "./geography";
import type { Coordinates } from "./geography";

type Props = { point: Coordinates | null; onPick: (point: Coordinates) => void };

export default function LocationPicker({ point, onPick }: Props) {
  const [map, setMap] = useState<MapRef | null>(null);
  const fromMap = useRef<Coordinates | null>(null);
  const latitude = point?.latitude;
  const longitude = point?.longitude;

  useEffect(() => {
    if (!map || latitude === undefined || longitude === undefined) return;
    if (latitude === fromMap.current?.latitude && longitude === fromMap.current?.longitude) return;
    fromMap.current = null;
    map.jumpTo({ center: [longitude, mapLatitude(latitude)], zoom: Math.max(map.getZoom(), 5) });
  }, [latitude, longitude, map]);

  function pick(lngLat: { lng: number; lat: number }) {
    const longitude = ((lngLat.lng + 180) % 360 + 360) % 360 - 180;
    const next = { latitude: Number(lngLat.lat.toFixed(6)), longitude: Number(longitude.toFixed(6)) };
    if (!hasCoordinates(next)) return;
    fromMap.current = next;
    onPick(next);
  }

  return (
    <MapSurface
      ref={setMap}
      label="Select zone location"
      picker
      initialViewState={point ? { latitude: mapLatitude(point.latitude), longitude: point.longitude, zoom: 9 } : DEFAULT_MAP_VIEW}
      onClick={(event) => pick(event.lngLat)}
    >
      {point && (
        <Marker
          longitude={point.longitude}
          latitude={point.latitude}
          color="#b42318"
          draggable
          onClick={(event) => event.originalEvent.stopPropagation()}
          onDragEnd={(event) => pick(event.lngLat)}
        />
      )}
    </MapSurface>
  );
}
