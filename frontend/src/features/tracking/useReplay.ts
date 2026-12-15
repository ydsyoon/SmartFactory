"use client";

import { useEffect, useMemo, useState } from "react";
import type { LocationMessage } from "@/domain/schemas";

export const REPLAY_SPEEDS = [1, 5, 10, 30, 60] as const;

/** 이력 지점을 실제 시간 간격에 배속을 곱해 재생한다. */
export function useReplay(points: readonly LocationMessage[]) {
  const [index, setIndex] = useState(0);
  const [playing, setPlaying] = useState(false);
  const [speed, setSpeed] = useState<number>(10);
  const [source, setSource] = useState(points);

  // 새 이력이 들어오면 처음부터(렌더 중 상태 조정 패턴)
  if (source !== points) {
    setSource(points);
    setIndex(0);
    setPlaying(false);
  }

  useEffect(() => {
    if (!playing || index >= points.length - 1) return;
    const gap = Date.parse(points[index + 1]!.readAt) - Date.parse(points[index]!.readAt);
    const timer = setTimeout(() => setIndex((i) => Math.min(i + 1, points.length - 1)), Math.max(16, Math.min(2000, gap / speed)));
    return () => clearTimeout(timer);
  }, [playing, index, points, speed]);

  const trail = useMemo(() => points.slice(0, index + 1), [points, index]);
  const current = points[index] ?? null;
  const atEnd = index >= points.length - 1;

  return {
    index,
    playing: playing && !atEnd,
    speed,
    trail,
    current,
    setSpeed,
    seek: (i: number) => setIndex(Math.max(0, Math.min(points.length - 1, i))),
    toggle: () => {
      if (playing && !atEnd) {
        setPlaying(false);
        return;
      }
      if (atEnd) setIndex(0);
      setPlaying(true);
    },
  };
}
