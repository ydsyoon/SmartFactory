"use client";

import { useAtomValue } from "jotai";
import { useEffect, useMemo, useRef, useState } from "react";
import { hasRole, useAckAlarm, useSession } from "@/api/queries";
import { groupBySource, isFlood, PRIORITY_LABEL, priorityOf, pruneShelved, type AlarmPriority } from "@/domain/alarms";
import { formatDateTime } from "@/domain/time";
import { Badge, Button, Card, inputClass, KpiTile, PageHeader, QueryState } from "@/design-system";
import { useUiStore } from "@/features/shell/uiStore";
import { useMergedAlarms, useUnackedAlarmCount, type MergedAlarm } from "@/realtime/hooks";
import { nowAtom } from "@/realtime/store";

const PRIORITY_TONE = { 1: "critical", 2: "caution", 3: "normal" } as const;

function AlarmRow({ alarm, canAck }: { alarm: MergedAlarm; canAck: boolean }) {
  const ack = useAckAlarm();
  const shelve = useUiStore((s) => s.shelve);
  const p = priorityOf(alarm.level, alarm.source);
  return (
    <li className="flex flex-wrap items-center gap-2 border-t border-border py-1.5 text-sm" data-testid="alarm-row" data-acked={alarm.acked}>
      <Badge tone={PRIORITY_TONE[p]} className={p === 1 && !alarm.acked ? "sf-blink" : undefined}>
        {PRIORITY_LABEL[p]}
      </Badge>
      <span className="w-20 text-xs text-muted">{alarm.level}</span>
      <span className="w-32 truncate font-mono text-xs">{alarm.source}</span>
      <span className="min-w-0 flex-1">{alarm.message}</span>
      <span className="text-xs text-muted">{formatDateTime(new Date(alarm.at).toISOString())}</span>
      {alarm.acked ? (
        <span className="w-28 text-right text-xs text-muted">확인됨</span>
      ) : (
        <span className="flex w-auto gap-1">
          {canAck && alarm.alarmId != null && (
            <Button size="sm" variant="primary" disabled={ack.isPending} onClick={() => ack.mutate(alarm.alarmId!)}>
              확인
            </Button>
          )}
          <Button size="sm" variant="ghost" onClick={() => shelve(alarm.key, 15)} title="15분 보류(화면에서 숨김, 해제 시 다시 표시)">
            보류 15분
          </Button>
        </span>
      )}
      {ack.error && <span className="w-full text-xs text-critical">{ack.error.message}</span>}
    </li>
  );
}

function useVoiceAlerts(alarms: MergedAlarm[]) {
  const enabled = useUiStore((s) => s.voiceAlerts);
  const spoken = useRef<Set<string> | null>(null);
  useEffect(() => {
    if (spoken.current === null) {
      // 화면을 연 시점의 알람은 읽지 않는다.
      spoken.current = new Set(alarms.map((a) => a.key));
      return;
    }
    for (const a of alarms) {
      if (spoken.current.has(a.key)) continue;
      spoken.current.add(a.key);
      if (enabled && !a.acked && priorityOf(a.level, a.source) === 1 && typeof speechSynthesis !== "undefined") {
        const u = new SpeechSynthesisUtterance(`긴급 알람. ${a.source}. ${a.message}`);
        u.lang = "ko-KR";
        speechSynthesis.speak(u);
      }
    }
  }, [alarms, enabled]);
}

export function Alarms() {
  const { data: session } = useSession();
  const { alarms, isLoading, error } = useMergedAlarms(300);
  const now = useAtomValue(nowAtom);
  const shelved = useUiStore((s) => s.shelved);
  const setShelved = useUiStore((s) => s.setShelved);
  const unshelve = useUiStore((s) => s.unshelve);
  const voice = useUiStore((s) => s.voiceAlerts);
  const setVoice = useUiStore((s) => s.setVoiceAlerts);
  const [unackedOnly, setUnackedOnly] = useState(true);
  const [priority, setPriority] = useState<AlarmPriority | 0>(0);
  const [query, setQuery] = useState("");
  const [grouped, setGrouped] = useState(false);
  const canAck = hasRole(session, "OPERATOR");

  useVoiceAlerts(alarms);

  useEffect(() => {
    if (!now) return;
    const pruned = pruneShelved(shelved, now);
    if (Object.keys(pruned).length !== Object.keys(shelved).length) setShelved(pruned);
  }, [now, shelved, setShelved]);

  const active = useMemo(
    () =>
      alarms.filter((a) => {
        if (unackedOnly && a.acked) return false;
        if (shelved[a.key] && shelved[a.key]! > now) return false;
        if (priority && priorityOf(a.level, a.source) !== priority) return false;
        const q = query.trim().toLowerCase();
        return !q || a.source.toLowerCase().includes(q) || a.message.toLowerCase().includes(q);
      }),
    [alarms, unackedOnly, shelved, now, priority, query],
  );

  const unacked = alarms.filter((a) => !a.acked);
  const unackedCount = useUnackedAlarmCount();
  const flood = isFlood(unacked.map((a) => ({ source: a.source, at: a.at })), now);
  const shelvedList = alarms.filter((a) => shelved[a.key] && shelved[a.key]! > now);
  const groups = useMemo(() => groupBySource(active.map((a) => ({ ...a, at: a.at }))), [active]);

  return (
    <div className="space-y-3">
      <PageHeader
        title="알람 센터"
        description="ISA-18.2 기반 우선순위·보류(shelving)·폭주 감지·원인별 묶음. 확인(ACK)은 감사 로그에 기록됩니다."
        actions={
          <label className="flex items-center gap-1 text-sm">
            <input type="checkbox" checked={voice} onChange={(e) => setVoice(e.target.checked)} /> 긴급 알람 음성 안내
          </label>
        }
      />
      <div className="grid grid-cols-2 gap-3 md:grid-cols-4">
        <KpiTile label="미확인" value={`${unackedCount.count}${unackedCount.capped ? "+" : ""}`} unit="건" tone={unackedCount.count ? "caution" : "normal"} testId="kpi-unacked" />
        <KpiTile label="긴급(최근 300건 중 미확인)" value={unacked.filter((a) => priorityOf(a.level, a.source) === 1).length} unit="건" tone={unacked.some((a) => priorityOf(a.level, a.source) === 1) ? "critical" : "normal"} />
        <KpiTile label="보류 중" value={shelvedList.length} unit="건" />
        <KpiTile label="폭주 상태" value={flood ? "폭주" : "정상"} tone={flood ? "critical" : "normal"} hint="10분 10건 초과" />
      </div>
      <Card
        title={`알람 ${active.length}건`}
        actions={
          <>
            <input className={inputClass} placeholder="발생원/내용 검색" value={query} onChange={(e) => setQuery(e.target.value)} aria-label="알람 검색" />
            <select className={inputClass} value={priority} onChange={(e) => setPriority(Number(e.target.value) as AlarmPriority | 0)} aria-label="우선순위 필터">
              <option value={0}>전체 우선순위</option>
              <option value={1}>긴급</option>
              <option value={2}>주의</option>
              <option value={3}>정보</option>
            </select>
            <label className="flex items-center gap-1 text-sm">
              <input type="checkbox" checked={unackedOnly} onChange={(e) => setUnackedOnly(e.target.checked)} /> 미확인만
            </label>
            <label className="flex items-center gap-1 text-sm">
              <input type="checkbox" checked={grouped} onChange={(e) => setGrouped(e.target.checked)} /> 원인별 묶음
            </label>
          </>
        }
      >
        <QueryState isLoading={isLoading} error={error}>
          {grouped ? (
            <div className="space-y-2">
              {groups.map((g) => (
                <details key={g.source} className="rounded border border-border p-2" open={g.items.length <= 3}>
                  <summary className="cursor-pointer text-sm font-semibold">
                    <span className="font-mono">{g.source}</span> · {g.items.length}건 · 최근 {formatDateTime(new Date(g.latestAt).toISOString())}
                  </summary>
                  <ul>
                    {g.items.map((a) => (
                      <AlarmRow key={a.key} alarm={a} canAck={canAck} />
                    ))}
                  </ul>
                </details>
              ))}
              {groups.length === 0 && <p className="text-sm text-muted">표시할 알람이 없습니다.</p>}
            </div>
          ) : (
            <ul className="max-h-[560px] overflow-auto" data-testid="alarm-list">
              {active.map((a) => (
                <AlarmRow key={a.key} alarm={a} canAck={canAck} />
              ))}
              {active.length === 0 && <li className="py-6 text-center text-sm text-muted">표시할 알람이 없습니다.</li>}
            </ul>
          )}
        </QueryState>
      </Card>
      {shelvedList.length > 0 && (
        <Card title="보류된 알람">
          <ul className="space-y-1 text-sm">
            {shelvedList.map((a) => (
              <li key={a.key} className="flex items-center gap-2">
                <span className="font-mono text-xs">{a.source}</span>
                <span className="flex-1">{a.message}</span>
                <span className="text-xs text-muted">해제 {formatDateTime(new Date(shelved[a.key]!).toISOString()).slice(-8)}</span>
                <Button size="sm" variant="ghost" onClick={() => unshelve(a.key)}>
                  보류 해제
                </Button>
              </li>
            ))}
          </ul>
        </Card>
      )}
    </div>
  );
}
