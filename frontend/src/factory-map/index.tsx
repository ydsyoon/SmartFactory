"use client";

import dynamic from "next/dynamic";
import type { FactoryMapProps } from "./FactoryMap";

/** OpenLayers 는 브라우저 전용이라 SSR 에서 제외하고 코드 분할한다. */
export const FactoryMap = dynamic<FactoryMapProps>(() => import("./FactoryMap"), {
  ssr: false,
  loading: () => <div className="h-[320px] animate-pulse rounded border border-border bg-surface-2" />,
});

export function MapLegend() {
  return (
    <div className="flex flex-wrap items-center gap-3 text-xs text-muted">
      <span className="flex items-center gap-1">
        <span className="inline-block size-2.5 rounded-full bg-accent" /> 정상
      </span>
      <span className="flex items-center gap-1">
        <span className="inline-block size-3 bg-critical [clip-path:polygon(50%_0,100%_100%,0_100%)]" /> 검사 NG(수리 경유)
      </span>
      <span className="flex items-center gap-1">
        <span className="inline-block size-2.5 rounded-full bg-offline" /> 미매핑/끊김
      </span>
      <span className="flex items-center gap-1">
        <span className="inline-block size-2.5 rotate-45 bg-select" /> 선택·재생
      </span>
    </div>
  );
}
