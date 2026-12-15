import type { ConnectionState, RealtimeEvent, Transport } from "./types";

export interface ConnectionOptions {
  primary: Transport;
  fallback?: Transport;
  onEvent(event: RealtimeEvent): void;
  onState(state: ConnectionState, transport: Transport["name"] | null): void;
  onResync?(): void;
  /** 주 전송이 이 시간 안에 열리지 않으면 대체 전송(Polling)으로 전환 */
  fallbackAfterMs?: number;
  timers?: { setTimeout: typeof setTimeout; clearTimeout: typeof clearTimeout };
}

/**
 * 주 전송(STOMP/SSE)과 대체 전송(Polling)을 관리한다.
 * 주 전송은 자체 재연결을 계속 시도하고, 그동안 Polling 으로 화면을 유지하다가 주 전송이 복구되면 되돌아간다.
 */
export class ConnectionManager {
  private primaryOpen = false;
  private fallbackActive = false;
  private fallbackTimer: ReturnType<typeof setTimeout> | null = null;
  private running = false;
  private readonly timers: NonNullable<ConnectionOptions["timers"]>;
  private readonly fallbackAfterMs: number;

  constructor(private readonly options: ConnectionOptions) {
    // 브라우저의 setTimeout 은 window 외의 this 로 호출하면 Illegal invocation 이므로 감싸서 쓴다.
    this.timers = options.timers ?? {
      setTimeout: ((cb: () => void, ms?: number) => setTimeout(cb, ms)) as typeof setTimeout,
      clearTimeout: ((id?: ReturnType<typeof setTimeout>) => clearTimeout(id)) as typeof clearTimeout,
    };
    this.fallbackAfterMs = options.fallbackAfterMs ?? 5000;
  }

  start(): void {
    if (this.running) return;
    this.running = true;
    this.options.onState("connecting", this.options.primary.name);
    this.options.primary.start({
      onOpen: () => {
        this.primaryOpen = true;
        this.cancelFallbackTimer();
        this.stopFallback();
        this.options.onState("live", this.options.primary.name);
        // 끊긴 동안 놓쳤을 수 있으므로 복구 시 스냅샷을 다시 맞춘다.
        this.options.onResync?.();
      },
      onEvent: (e) => this.options.onEvent(e),
      onClose: () => {
        if (!this.running) return;
        this.primaryOpen = false;
        if (!this.fallbackActive) {
          this.options.onState("connecting", this.options.primary.name);
          this.armFallback();
        }
      },
      onResync: () => this.options.onResync?.(),
    });
    this.armFallback();
  }

  stop(): void {
    this.running = false;
    this.cancelFallbackTimer();
    this.options.primary.stop();
    this.stopFallback();
    this.options.onState("idle", null);
  }

  private armFallback(): void {
    if (this.fallbackTimer || this.primaryOpen) return;
    this.fallbackTimer = this.timers.setTimeout(() => {
      this.fallbackTimer = null;
      if (!this.running || this.primaryOpen) return;
      this.startFallback();
    }, this.fallbackAfterMs);
  }

  private cancelFallbackTimer(): void {
    if (this.fallbackTimer) this.timers.clearTimeout(this.fallbackTimer);
    this.fallbackTimer = null;
  }

  private startFallback(): void {
    const fallback = this.options.fallback;
    if (!fallback) {
      this.options.onState("offline", null);
      return;
    }
    this.fallbackActive = true;
    fallback.start({
      onOpen: () => {
        if (this.fallbackActive && !this.primaryOpen) this.options.onState("polling", fallback.name);
      },
      onEvent: (e) => {
        if (this.fallbackActive) this.options.onEvent(e);
      },
      onClose: () => {
        if (this.fallbackActive && !this.primaryOpen) this.options.onState("offline", null);
      },
    });
  }

  private stopFallback(): void {
    if (!this.fallbackActive) return;
    this.fallbackActive = false;
    this.options.fallback?.stop();
  }
}
