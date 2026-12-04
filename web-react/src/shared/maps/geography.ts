export interface Coordinates {
  latitude: number;
  longitude: number;
}

export interface GeoMarker extends Coordinates {
  id: string;
  name: string;
}

export const DEFAULT_MAP_VIEW = { longitude: 0, latitude: 15, zoom: 0.5, bearing: 0, pitch: 0 };

export function hasCoordinates<T extends { latitude?: unknown; longitude?: unknown }>(
  point: T,
): point is T & Coordinates {
  const { latitude, longitude } = point;
  return typeof latitude === "number" && Number.isFinite(latitude) && Math.abs(latitude) <= 90
    && typeof longitude === "number" && Number.isFinite(longitude) && Math.abs(longitude) <= 180;
}

export function parseCoordinate(value: string): number {
  return /^[-+]?(?:\d+(?:\.\d*)?|\.\d+)(?:e[-+]?\d+)?$/i.test(value.trim()) ? Number(value) : NaN;
}

export const roundCoordinate = (value: number): number => Number(value.toFixed(6));

// Constrain the camera to the Mercator basemap. Pass the original coordinates to markers.
export const mapLatitude = (latitude: number) => Math.max(-85.051129, Math.min(85.051129, latitude));

export function markerBounds(points: readonly Coordinates[]): [[number, number], [number, number]] | null {
  if (!points.length) return null;
  const longitudes = points.map((p) => p.longitude).sort((a, b) => a - b);
  let west = longitudes[0];
  let east = longitudes[longitudes.length - 1];
  let largestGap = west + 360 - east;

  // Fit the arc outside the largest gap, including when it crosses the antimeridian.
  for (let index = 1; index < longitudes.length; index++) {
    const gap = longitudes[index] - longitudes[index - 1];
    if (gap > largestGap) {
      largestGap = gap;
      west = longitudes[index];
      east = longitudes[index - 1] + 360;
    }
  }
  const latitudes = points.map((point) => mapLatitude(point.latitude));
  return [[west, Math.min(...latitudes)], [east, Math.max(...latitudes)]];
}
