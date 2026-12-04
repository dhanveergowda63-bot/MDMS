import { useEffect, useRef, useState } from "react";
import { Marker } from "react-map-gl/maplibre";
import type { MapRef } from "react-map-gl/maplibre";
import MapSurface from "./MapSurface";
import { DEFAULT_MAP_VIEW, hasCoordinates, mapLatitude, roundCoordinate } from "./geography";
import type { Coordinates } from "./geography";

type Props = {
  point: Coordinates | null;
  onPick: (point: Coordinates) => void;
  label?: string;
  initialCenter?: Coordinates;
};

export default function LocationPicker({ point, onPick, label = "Select zone location", initialCenter }: Props) {
  const [map, setMap] = useState<MapRef | null>(null);
  const fromMap = useRef<Coordinates | null>(null);
  const centeredMap = useRef<MapRef | null>(null);
  const latitude = point?.latitude;
  const longitude = point?.longitude;
  const initialLatitude = initialCenter?.latitude;
  const initialLongitude = initialCenter?.longitude;

  useEffect(() => {
    if (!map) return;
    if (latitude === undefined || longitude === undefined) {
      fromMap.current = null;
      if (centeredMap.current !== map && initialLatitude !== undefined && initialLongitude !== undefined) {
        centeredMap.current = map;
        map.jumpTo({ center: [initialLongitude, mapLatitude(initialLatitude)], zoom: 9 });
      }
      return;
    }
    centeredMap.current = map;
    const picked = fromMap.current;
    fromMap.current = null;
    if (latitude === picked?.latitude && longitude === picked?.longitude) return;
    map.jumpTo({ center: [longitude, mapLatitude(latitude)], zoom: Math.max(map.getZoom(), 5) });
  }, [latitude, longitude, map, initialLatitude, initialLongitude]);

  function pick(lngLat: { lng: number; lat: number }) {
    const longitude = ((lngLat.lng + 180) % 360 + 360) % 360 - 180;
    const next = { latitude: roundCoordinate(lngLat.lat), longitude: roundCoordinate(longitude) };
    if (!hasCoordinates(next)) return;
    fromMap.current = next;
    onPick(next);
  }

  const center = point ?? initialCenter;
  return (
    <MapSurface
      ref={setMap}
      label={label}
      picker
      initialViewState={center ? { latitude: mapLatitude(center.latitude), longitude: center.longitude, zoom: 9 } : DEFAULT_MAP_VIEW}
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
