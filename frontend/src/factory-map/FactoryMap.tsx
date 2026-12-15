"use client";

import "ol/ol.css";
import { useStore } from "jotai";
import OlMap from "ol/Map";
import View from "ol/View";
import Feature from "ol/Feature";
import Point from "ol/geom/Point";
import Polygon from "ol/geom/Polygon";
import LineString from "ol/geom/LineString";
import VectorLayer from "ol/layer/Vector";
import HeatmapLayer from "ol/layer/Heatmap";
import VectorSource from "ol/source/Vector";
import Projection from "ol/proj/Projection";
import { Circle as CircleStyle, Fill, RegularShape, Stroke, Style, Text } from "ol/style";
import { useEffect, useRef } from "react";
import { FACTORY_EXTENT, ZONES } from "@/domain/factory";
import { freshnessOf } from "@/domain/time";
import { HEAT_CELL, HEAT_COLS, heatAtom, ngVinsAtom, vehiclesAtom, type VehicleState } from "@/realtime/store";

export interface TrailPoint {
  x: number;
  y: number;
}

export interface FactoryMapProps {
  height?: number;
  selectedVin?: string | null;
  onSelect?: (vin: string | null) => void;
  trail?: readonly TrailPoint[];
  replayPoint?: TrailPoint | null;
  showHeatmap?: boolean;
  showLabels?: boolean;
}

const projection = new Projection({
  code: "SF-FACTORY",
  units: "m",
  extent: [FACTORY_EXTENT.minX - 20, -FACTORY_EXTENT.maxY - 20, FACTORY_EXTENT.maxX + 20, FACTORY_EXTENT.minY + 20],
});

/** 공장 좌표(미터, y 아래 방향) → 지도 좌표(y 위 방향) */
const toMap = (x: number, y: number): [number, number] => [x, -y];

function cssVar(name: string, fallback: string): string {
  if (typeof window === "undefined") return fallback;
  return getComputedStyle(document.documentElement).getPropertyValue(name).trim() || fallback;
}

/**
 * 공장 2D 맵(OpenLayers, 미터 좌표계). 차량 위치는 React 렌더를 거치지 않고
 * Jotai store 구독으로 피처만 갱신해 수백 대에서도 프레임을 유지한다.
 */
export default function FactoryMap({
  height = 320,
  selectedVin = null,
  onSelect,
  trail,
  replayPoint,
  showHeatmap = false,
  showLabels = true,
}: FactoryMapProps) {
  const store = useStore();
  const targetRef = useRef<HTMLDivElement>(null);
  const mapRef = useRef<OlMap | null>(null);
  const layersRef = useRef<{
    vehicles: VectorSource;
    vehicleLayer: VectorLayer<VectorSource>;
    trail: VectorSource;
    heat: VectorSource;
    heatLayer: HeatmapLayer;
  } | null>(null);
  const propsRef = useRef({ selectedVin, onSelect, showLabels });

  useEffect(() => {
    propsRef.current = { selectedVin, onSelect, showLabels };
    layersRef.current?.vehicleLayer.changed();
  }, [selectedVin, onSelect, showLabels]);

  // 지도 생성(1회)
  useEffect(() => {
    if (!targetRef.current) return;
    const colors = {
      text: cssVar("--sf-text", "#1c2026"),
      muted: cssVar("--sf-muted", "#5b636e"),
      surface: cssVar("--sf-surface-2", "#dfe2e6"),
      border: cssVar("--sf-border", "#c5cad1"),
      vehicle: cssVar("--sf-vehicle", "#1f4e8c"),
      critical: cssVar("--sf-critical", "#c4161c"),
      offline: cssVar("--sf-offline", "#8a919b"),
      select: cssVar("--sf-select", "#d4a10a"),
      accent: cssVar("--sf-accent", "#1f4e8c"),
    };

    const zoneSource = new VectorSource({
      features: ZONES.map((z) => {
        const f = new Feature(
          new Polygon([[toMap(z.x, z.y), toMap(z.x + z.width, z.y), toMap(z.x + z.width, z.y + z.height), toMap(z.x, z.y + z.height), toMap(z.x, z.y)]]),
        );
        f.set("label", `${z.name} ${z.id}`);
        return f;
      }),
    });
    const zoneLayer = new VectorLayer({
      source: zoneSource,
      style: (f) =>
        new Style({
          fill: new Fill({ color: colors.surface }),
          stroke: new Stroke({ color: colors.border, width: 1.5 }),
          text: new Text({
            text: f.get("label") as string,
            font: "600 12px sans-serif",
            fill: new Fill({ color: colors.muted }),
            overflow: true,
            textAlign: "left",
            offsetX: -40,
            offsetY: -14,
          }),
        }),
    });

    const heat = new VectorSource();
    const heatLayer = new HeatmapLayer({ source: heat, blur: 18, radius: 12, opacity: 0.7, visible: false, weight: "weight" });

    const trailSource = new VectorSource();
    const trailLayer = new VectorLayer({
      source: trailSource,
      style: (f) =>
        f.getGeometry() instanceof LineString
          ? new Style({ stroke: new Stroke({ color: colors.select, width: 2, lineDash: [6, 4] }) })
          : new Style({
              image: new RegularShape({ points: 4, radius: 9, angle: Math.PI / 4, fill: new Fill({ color: colors.select }), stroke: new Stroke({ color: colors.text, width: 1 }) }),
            }),
    });

    const vehicles = new VectorSource();
    const styleCache = new Map<string, Style>();
    const vehicleLayer = new VectorLayer({
      source: vehicles,
      updateWhileAnimating: true,
      updateWhileInteracting: true,
      style: (f) => {
        const vin = f.get("vin") as string | null;
        const ng = f.get("ng") as boolean;
        const stale = f.get("stale") as boolean;
        const { selectedVin: selected, showLabels: labels } = propsRef.current;
        const isSelected = !!vin && vin === selected;
        const kind = !vin ? "unmapped" : ng ? "ng" : "normal";
        const label = labels ? (vin ?? (f.get("tagId") as string)).slice(-4) : "";
        const key = `${kind}|${stale}|${isSelected}|${label}`;
        let style = styleCache.get(key);
        if (!style) {
          const color = stale ? colors.offline : kind === "ng" ? colors.critical : kind === "unmapped" ? colors.offline : colors.vehicle;
          // NG 는 삼각형, 정상은 원: 색 없이도 구분 가능
          const image =
            kind === "ng"
              ? new RegularShape({ points: 3, radius: isSelected ? 9 : 7, fill: new Fill({ color }), stroke: new Stroke({ color: isSelected ? colors.select : "#fff", width: isSelected ? 3 : 1 }) })
              : new CircleStyle({ radius: isSelected ? 8 : 5.5, fill: new Fill({ color }), stroke: new Stroke({ color: isSelected ? colors.select : "#fff", width: isSelected ? 3 : 1 }) });
          style = new Style({
            image,
            zIndex: isSelected ? 10 : kind === "ng" ? 5 : 1,
            text: label
              ? new Text({ text: label, font: "11px monospace", offsetY: 14, fill: new Fill({ color: colors.text }) })
              : undefined,
          });
          styleCache.set(key, style);
        }
        return style;
      },
    });

    const map = new OlMap({
      target: targetRef.current,
      layers: [zoneLayer, heatLayer, trailLayer, vehicleLayer],
      view: new View({ projection, center: [200, -40], resolution: 1, minResolution: 0.05, maxResolution: 4 }),
      controls: [],
    });
    map.getView().fit([FACTORY_EXTENT.minX - 4, -FACTORY_EXTENT.maxY - 6, FACTORY_EXTENT.maxX + 4, FACTORY_EXTENT.minY + 6], { padding: [8, 8, 8, 8] });
    map.on("singleclick", (e) => {
      let vin: string | null = null;
      map.forEachFeatureAtPixel(e.pixel, (f) => {
        vin = (f.get("vin") as string | null) ?? null;
        return true;
      }, { layerFilter: (l) => l === vehicleLayer, hitTolerance: 6 });
      propsRef.current.onSelect?.(vin);
    });
    map.on("pointermove", (e) => {
      const hit = map.hasFeatureAtPixel(e.pixel, { layerFilter: (l) => l === vehicleLayer, hitTolerance: 6 });
      const el = map.getTargetElement();
      if (el) el.style.cursor = hit ? "pointer" : "";
    });

    mapRef.current = map;
    layersRef.current = { vehicles, vehicleLayer, trail: trailSource, heat, heatLayer };

    const sync = () => {
      const all = store.get(vehiclesAtom);
      const ng = store.get(ngVinsAtom);
      const now = Date.now();
      const seen = new Set<string>();
      for (const v of Object.values(all) as VehicleState[]) {
        seen.add(v.tagId);
        let f = vehicles.getFeatureById(v.tagId) as Feature<Point> | null;
        if (!f) {
          f = new Feature(new Point(toMap(v.x, v.y)));
          f.setId(v.tagId);
          vehicles.addFeature(f);
        } else {
          f.getGeometry()!.setCoordinates(toMap(v.x, v.y));
        }
        f.setProperties({ tagId: v.tagId, vin: v.vin, ng: !!(v.vin && ng[v.vin]), stale: freshnessOf(v.receivedAt, now) === "stale" }, true);
      }
      for (const f of vehicles.getFeatures()) if (!seen.has(String(f.getId()))) vehicles.removeFeature(f);
      vehicleLayer.changed();
    };
    const syncHeat = () => {
      const cells = store.get(heatAtom);
      const max = Math.max(1, ...cells);
      const features: Feature[] = [];
      cells.forEach((count, i) => {
        if (!count) return;
        const col = i % HEAT_COLS;
        const row = Math.floor(i / HEAT_COLS);
        const f = new Feature(new Point(toMap(col * HEAT_CELL + HEAT_CELL / 2, row * HEAT_CELL + HEAT_CELL / 2)));
        f.set("weight", count / max);
        features.push(f);
      });
      heat.clear(true);
      heat.addFeatures(features);
    };
    sync();
    syncHeat();
    const unsubVehicles = store.sub(vehiclesAtom, sync);
    const unsubNg = store.sub(ngVinsAtom, sync);
    let heatTimer: ReturnType<typeof setInterval> | null = setInterval(() => heatLayer.getVisible() && syncHeat(), 2000);
    const staleTimer = setInterval(sync, 5000);

    return () => {
      unsubVehicles();
      unsubNg();
      if (heatTimer) clearInterval(heatTimer);
      heatTimer = null;
      clearInterval(staleTimer);
      map.setTarget(undefined);
      mapRef.current = null;
      layersRef.current = null;
    };
  }, [store]);

  useEffect(() => {
    layersRef.current?.heatLayer.setVisible(showHeatmap);
  }, [showHeatmap]);

  useEffect(() => {
    const layers = layersRef.current;
    if (!layers) return;
    layers.trail.clear(true);
    const features: Feature[] = [];
    if (trail && trail.length > 1) features.push(new Feature(new LineString(trail.map((p) => toMap(p.x, p.y)))));
    if (replayPoint) features.push(new Feature(new Point(toMap(replayPoint.x, replayPoint.y))));
    layers.trail.addFeatures(features);
  }, [trail, replayPoint]);

  return (
    <div
      ref={targetRef}
      style={{ height }}
      className="w-full overflow-hidden rounded border border-border bg-surface"
      role="application"
      aria-label="공장 2D 맵: 차량 위치. 정상 차량은 원, 검사 NG 차량은 삼각형으로 표시"
      data-testid="factory-map"
    />
  );
}
