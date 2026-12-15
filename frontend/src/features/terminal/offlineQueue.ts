import type { JudgeInput } from "@/api/queries";

export interface QueuedJudge extends JudgeInput {
  id: string;
  queuedAt: number;
  attempts: number;
}

export type SendOutcome = { status: "sent" } | { status: "retry" } | { status: "rejected"; reason: string };

export interface FlushResult {
  remaining: QueuedJudge[];
  sent: QueuedJudge[];
  rejected: { item: QueuedJudge; reason: string }[];
}

/** 같은 VIN 의 대기 판정은 마지막 입력으로 교체한다(현장 재입력 우선). */
export function enqueue(queue: readonly QueuedJudge[], input: JudgeInput, now: number, id: string): QueuedJudge[] {
  return [...queue.filter((q) => q.vin !== input.vin), { ...input, id, queuedAt: now, attempts: 0 }];
}

/**
 * 순서대로 전송한다. 네트워크/서버 오류(retry)를 만나면 이후 항목은 순서 보장을 위해 남겨 둔다.
 * 업무 거부(4xx)는 재시도해도 같은 결과이므로 대기열에서 빼고 사유를 돌려준다.
 */
export async function flushQueue(queue: readonly QueuedJudge[], send: (item: QueuedJudge) => Promise<SendOutcome>): Promise<FlushResult> {
  const result: FlushResult = { remaining: [], sent: [], rejected: [] };
  for (let i = 0; i < queue.length; i++) {
    const item = queue[i]!;
    const outcome = await send(item);
    if (outcome.status === "sent") result.sent.push(item);
    else if (outcome.status === "rejected") result.rejected.push({ item, reason: outcome.reason });
    else {
      result.remaining.push({ ...item, attempts: item.attempts + 1 }, ...queue.slice(i + 1));
      break;
    }
  }
  return result;
}

const STORAGE_KEY = "sf-terminal-queue";

export function loadQueue(): QueuedJudge[] {
  try {
    const raw = localStorage.getItem(STORAGE_KEY);
    return raw ? (JSON.parse(raw) as QueuedJudge[]) : [];
  } catch {
    return [];
  }
}

export function saveQueue(queue: readonly QueuedJudge[]): void {
  try {
    localStorage.setItem(STORAGE_KEY, JSON.stringify(queue));
  } catch {
    /* 저장 불가 */
  }
}
