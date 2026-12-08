import { useEffect, useState } from "react";
import type { ComponentProps } from "react";
import Map, { NavigationControl } from "react-map-gl/maplibre";
import workerUrl from "maplibre-gl/dist/maplibre-gl-worker.mjs?worker&url";
import Button from "../components/ui/Button";
import { useTheme } from "../theme/theme-context";
import "maplibre-gl/dist/maplibre-gl.css";
import { useTranslation } from "../i18n/useTranslation";
import "./maps.css";

const customStyle = import.meta.env.VITE_MAP_STYLE_URL?.trim();

type Props = ComponentProps<typeof Map> & { label: string; picker?: boolean };

export default function MapSurface({ label, picker, children, ...props }: Props) {
  const { t } = useTranslation();
  const { theme } = useTheme();
  const mapStyle = customStyle || `https://tiles.openfreemap.org/styles/${theme === "dark" ? "dark" : "liberty"}`;
  const [attempt, setAttempt] = useState(0);
  const [ready, setReady] = useState(false);
  const [failure, setFailure] = useState<{ style: string; message: string; startup: boolean }>();
  const [timedOut, setTimedOut] = useState(false);

  useEffect(() => {
    if (ready) return;
    const timeout = window.setTimeout(() => setTimedOut(true), 15000);
    return () => window.clearTimeout(timeout);
  }, [attempt, ready]);

  const error = failure?.startup || failure?.style === mapStyle ? failure?.message : undefined;
  const message = error || (!ready && timedOut ? "The basemap is taking too long to load. Check the connection and map worker." : "");

  function retry() {
    setFailure(undefined);
    setTimedOut(false);
    setReady(false);
    setAttempt((previous) => previous + 1);
  }

  return (
    <>
      <div className={`mdms-map${picker ? " mdms-map--picker" : ""}`} role="region" aria-label={label && t(label)}>
        <Map
          key={attempt}
          {...props}
          mapStyle={mapStyle}
          workerUrl={workerUrl}
          cooperativeGestures
          onLoad={(event) => {
            setReady(true);
            props.onLoad?.(event);
          }}
          onError={(event) => {
            const startup = !event.target;
            setFailure({
              style: mapStyle,
              startup,
              message: startup
                ? "The interactive map could not start. Check browser WebGL 2 and map worker support."
                : "Some basemap resources could not load. Check your connection and map style configuration.",
            });
            props.onError?.(event);
          }}
        >
          <NavigationControl position="top-right" showCompass={false} />
          {children}
        </Map>
      </div>
      {message && (
        <div className="mdms-map__feedback">
          <span role="status">{t(message)}</span>
          <Button size="sm" onClick={retry}>Retry basemap</Button>
        </div>
      )}
      {!ready && !message && <p className="mdms-map__message muted" role="status">{t("Loading basemap…")}</p>}
    </>
  );
}
