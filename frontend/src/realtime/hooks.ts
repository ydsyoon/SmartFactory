"use client";

import { useAtomValue } from "jotai";
import { useMemo } from "react";
import { useAlarms, useEquipments } from "@/api/queries";
import { EQUIPMENTS } from "@/domain/factory";
import type { EquipmentStatus } from "@/domain/schemas";
import { alarmFeedAtom, connectionAtom, equipmentsAtom, nowAtom, vehiclesAtom, type EquipmentState } from "./store";

export interface EquipmentRow {
  equipId: string;
  processCode: string;
  plcIp: string | null;
  status: EquipmentStatus;
  counter: number | null;
  receivedAt: number | null;
  transitions: EquipmentState["transitions"];
}

/**
 * REST 스냅샷 + 실시간 상태 병합(실시간 값이 우선).
 * plc-connector 는 상태가 바뀔 때만 이벤트를 보내므로(PlcPoller), 마지막 이벤트 시각은 데이터 나이가 아니다.
 * 실시간 연결이 살아 있으면 현재값으로 보고, 끊기면 마지막 확인 시각(이벤트·REST 조회 중 최신)부터 나이를 센다.
 */
export function useEquipmentRows(): { rows: EquipmentRow[]; isLoading: boolean; error: unknown } {
  const { data, isLoading, error, dataUpdatedAt } = useEquipments();
  const live = useAtomValue(equipmentsAtom);
  const connection = useAtomValue(connectionAtom);
  const now = useAtomValue(nowAtom);
  const streamLive = connection.state === "live";
  const rows = useMemo(() => {
    const base = data ?? EQUIPMENTS.map((e) => ({ ...e, plcIp: null, status: "UNKNOWN" as const }));
    return base.map((e) => {
      const l = live[e.equipId];
      const confirmedAt = Math.max(l?.receivedAt ?? 0, data ? dataUpdatedAt : 0) || null;
      return {
        equipId: e.equipId,
        processCode: e.processCode,
        plcIp: e.plcIp,
        status: l?.status ?? e.status,
        counter: l?.counter ?? null,
        receivedAt: streamLive && confirmedAt ? Math.max(confirmedAt, now) : confirmedAt,
        transitions: l?.transitions ?? [],
      };
    });
  }, [data, dataUpdatedAt, live, streamLive, now]);
  return { rows, isLoading: isLoading && !data, error };
}

export interface MergedAlarm {
  key: string;
  alarmId: number | null;
  level: "CRITICAL" | "WARN" | "INFO";
  source: string;
  message: string;
  acked: boolean;
  at: number;
}

function parseLocal(iso: string | undefined): number {
  if (!iso) return Date.now();
  const t = Date.parse(/[zZ]|[+-]\d\d:\d\d$/.test(iso) ? iso : `${iso}+09:00`);
  return Number.isNaN(t) ? Date.now() : t;
}

/** REST 알람 목록 + 실시간 피드 병합(alarmId 기준 중복 제거, 최신순). */
export function useMergedAlarms(limit = 200): { alarms: MergedAlarm[]; isLoading: boolean; error: unknown } {
  const { data, isLoading, error } = useAlarms(undefined, limit);
  const feed = useAtomValue(alarmFeedAtom);
  const alarms = useMemo(() => {
    const byKey = new Map<string, MergedAlarm>();
    for (const a of data ?? []) {
      byKey.set(`a${a.alarmId}`, {
        key: `a${a.alarmId}`,
        alarmId: a.alarmId,
        level: a.level,
        source: a.source,
        message: a.message,
        acked: a.ackYn === "Y",
        at: parseLocal(a.createdAt),
      });
    }
    for (const f of feed) {
      if (byKey.has(f.key)) continue;
      byKey.set(f.key, {
        key: f.key,
        alarmId: f.alarmId,
        level: f.level,
        source: f.source,
        message: f.message,
        acked: false,
        at: f.receivedAt,
      });
    }
    return [...byKey.values()].sort((a, b) => b.at - a.at).slice(0, limit);
  }, [data, feed, limit]);
  return { alarms, isLoading: isLoading && !data, error };
}

export function useVehicleList() {
  const vehicles = useAtomValue(vehiclesAtom);
  return useMemo(() => Object.values(vehicles), [vehicles]);
}

const UNACKED_LIMIT = 1000;

/** 미확인 알람 수: REST 미확인 목록(상한 1000) + 그 뒤 실시간으로 들어온 알람. 상한에 닿으면 capped. */
export function useUnackedAlarmCount(): { count: number; capped: boolean; critical: boolean } {
  const { data, dataUpdatedAt } = useAlarms("N", UNACKED_LIMIT);
  const feed = useAtomValue(alarmFeedAtom);
  return useMemo(() => {
    const keys = new Set((data ?? []).map((a) => `a${a.alarmId}`));
    // 스냅샷 이후 도착분만 더한다(그 전 실시간 알람은 스냅샷에 이미 반영됐거나 확인 처리됨).
    const fresh = feed.filter((f) => !keys.has(f.key) && f.receivedAt > dataUpdatedAt);
    const count = keys.size + fresh.length;
    return {
      count,
      capped: (data?.length ?? 0) >= UNACKED_LIMIT,
      critical: (data ?? []).some((a) => a.level === "CRITICAL") || fresh.some((f) => f.level === "CRITICAL"),
    };
  }, [data, dataUpdatedAt, feed]);
}
