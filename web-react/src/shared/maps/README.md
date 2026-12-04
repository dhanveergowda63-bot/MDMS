# MDMS map foundation

`MapSurface` supplies the MapLibre canvas, same-origin Vite worker, navigation, attribution, theme styles and map error feedback. It uses OpenFreeMap Liberty and Dark by default. Set `VITE_MAP_STYLE_URL` in `web-react/.env.local` to use another MapLibre style in both themes. OpenFreeMap has no API key. The browser needs WebGL 2 and access to the style and its tile, sprite and font URLs.

`geography.ts` validates decimal coordinates and calculates bounds, including points on opposite sides of the antimeridian. Markers receive longitude and latitude from the API in that order. The default Web Mercator basemap projects locations beyond its latitude limits to the edges of the map.

The Enterprise dashboard reads all pages of the authenticated zone list. It draws active zones with valid coordinates as soon as those records arrive. The statistics service joins daily consumption and open critical alerts by zone ID. Consumption uses the latest month with readings in India time, and the chart and popup share each zone's consumption request. Successful zone writes invalidate both dashboard and management data. Navigating to the dashboard also loads a fresh snapshot, and **Refresh zones** requests another one while the dashboard is open.

## Future Zone Admin meter map

Reuse the map surface, coordinate validation, bounds and stable marker IDs. Use an authorized API to return each meter's own coordinates and scope results to the signed-in Zone Admin's zone. Extend `GeoMarker` with the minimum meter fields needed to render it. Associate consumption, last reading, communication status and alerts by meter ID. Include customer information only where the API authorizes it, and link the popup to the meter-details route available to that role.

Define precedence when a meter is both inactive and has alerts. The future map can use green for healthy active meters, amber for warnings, red for critical alerts and grey for inactive meters, with explicit status labels alongside color. For dense views, use a clustered MapLibre GeoJSON source and severity filters while retaining stable meter IDs for selection and navigation.
