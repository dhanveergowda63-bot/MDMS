# MDMS map foundation

`MapSurface` supplies the MapLibre canvas, same-origin Vite worker, navigation, attribution, theme styles and map error feedback. It uses OpenFreeMap Liberty and Dark by default. Set `VITE_MAP_STYLE_URL` in `web-react/.env.local` to use another MapLibre style in both themes. OpenFreeMap has no API key. The browser needs WebGL 2 and access to the style and its tile, sprite and font URLs.

`geography.ts` validates decimal coordinates and calculates bounds, including points on opposite sides of the antimeridian. Markers receive longitude and latitude from the API in that order. The default Web Mercator basemap projects locations beyond its latitude limits to the edges of the map.

The Enterprise dashboard reads all pages of the authenticated zone list. It draws active zones with valid coordinates as soon as those records arrive. The statistics service joins daily consumption and open critical alerts by zone ID. Consumption uses the latest month with readings in India time, and the chart and popup share each zone's consumption request. Successful zone writes invalidate both dashboard and management data. Navigating to the dashboard also loads a fresh snapshot, and **Refresh zones** requests another one while the dashboard is open.

## Zone Admin meter locations

The Zone Dashboard loads all pages of the signed-in administrator's zone meters and unresolved alerts. Markers use each meter's saved coordinate pair and join the mapped alert records by meter number. Coverage includes every status. The links under **Meters without a location** open the existing server-side meter search so an admin can find the record and edit it.

The map checks deactivation first, followed by unresolved critical alerts, unresolved warning alerts, pending status and healthy status. Unknown is the fallback. Open and acknowledged alerts both contribute to the unresolved totals. Healthy means an active meter had no unresolved warning or critical alerts in the latest successful alert response. If alerts fail to load, the dashboard keeps the meter locations and can retry with **Refresh map**.

In Add/Edit Meter, the picker uses the assigned zone's coordinates for the initial camera when the meter has no valid saved point. Clicking, dragging or typing sets the meter's own coordinates. The form sends a coordinate pair rounded to six decimal places. Manual creation requires a pair. Existing meters and CSV imports can remain unmapped. The dashboard reloads on navigation, and **Refresh map** reloads the meter, alert and zone snapshots without resetting the view when the positions are unchanged.

The deployed API must return and persist nullable meter coordinates on the existing meter endpoints, and its database must have the corresponding applied migration. Service-area validation would require zone boundary geometry. Individual DOM markers suit the current seed sizes. Clustering and explicit handling for many overlapping points are future enhancements for denser zones.
