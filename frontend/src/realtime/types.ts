import {
  AlarmMessage,
  EquipmentMessage,
  JudgeMessage,
  LocationMessage,
  TagStatusMessage,
} from "@/domain/schemas";

export type Topic = "location" | "equipment" | "inspection" | "alarm" | "tagStatus";

export type RealtimeEvent =
  | { topic: "location"; seq?: number; data: LocationMessage }
  | { topic: "equipment"; seq?: number; data: EquipmentMessage }
  | { topic: "inspection"; seq?: number; data: JudgeMessage }
  | { topic: "alarm"; seq?: number; data: AlarmMessage }
  | { topic: "tagStatus"; seq?: number; data: TagStatusMessage };

/** core-api STOMP 토픽(IF-09) ↔ 내부 토픽 */
export const STOMP_DESTINATIONS: Record<Topic, string> = {
  location: "/topic/locations",
  equipment: "/topic/equipments",
  inspection: "/topic/inspections",
  alarm: "/topic/alarms",
  tagStatus: "/topic/tag-status",
};

const SCHEMAS = {
  location: LocationMessage,
  equipment: EquipmentMessage,
  inspection: JudgeMessage,
  alarm: AlarmMessage,
  tagStatus: TagStatusMessage,
} as const;

/** 수신 원문을 검증해 이벤트로 만든다. 형식이 틀리면 null(화면을 깨뜨리지 않고 버린다). */
export function decodeEvent(topic: Topic, raw: unknown, seq?: number): RealtimeEvent | null {
  const parsed = SCHEMAS[topic].safeParse(raw);
  if (!parsed.success) return null;
  return { topic, seq, data: parsed.data } as RealtimeEvent;
}

export interface Received<T> {
  data: T;
  receivedAt: number;
}

/** 한 프레임 동안 모인 이벤트. 상태성 이벤트는 키별 최신값만, 사건성 이벤트는 모두 담는다. */
export interface Batch {
  locations: Map<string, Received<LocationMessage>>;
  equipments: Map<string, Received<EquipmentMessage>>;
  tagStatuses: Map<string, Received<TagStatusMessage>>;
  alarms: Received<AlarmMessage>[];
  inspections: Received<JudgeMessage>[];
  /** 배치 내 가장 오래된 이벤트 수신 시각(반영 지연 측정용) */
  oldestReceivedAt: number;
  eventCount: number;
}

export interface RealtimeSink {
  apply(batch: Batch, now: number): void;
}

export type ConnectionState = "idle" | "connecting" | "live" | "polling" | "offline";

export interface TransportHandlers {
  onOpen(): void;
  onEvent(event: RealtimeEvent): void;
  onClose(reason?: string): void;
  /** 서버가 이어받기 불가를 알린 경우(스냅샷 재동기화 필요) */
  onResync?(): void;
}

export interface Transport {
  readonly name: "stomp" | "sse" | "polling";
  start(handlers: TransportHandlers): void;
  stop(): void;
}
