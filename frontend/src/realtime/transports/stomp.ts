import { Client, ReconnectionTimeMode } from "@stomp/stompjs";
import { decodeEvent, STOMP_DESTINATIONS, type Topic, type Transport, type TransportHandlers } from "../types";

interface Ticket {
  url: string;
  token: string;
}

async function fetchTicket(): Promise<Ticket> {
  const res = await fetch("/api/session/ws-ticket", { cache: "no-store" });
  if (!res.ok) throw new Error(`ws-ticket ${res.status}`);
  return (await res.json()) as Ticket;
}

/** core-api STOMP(/ws). 연결 시도마다 BFF 에서 자격 증명을 새로 받고, 지수 백오프로 재연결한다. */
export class StompTransport implements Transport {
  readonly name = "stomp" as const;
  private client: Client | null = null;
  private retryTimer: ReturnType<typeof setTimeout> | null = null;
  private stopped = true;

  start(handlers: TransportHandlers): void {
    this.stopped = false;
    void this.connect(handlers);
  }

  private async connect(handlers: TransportHandlers): Promise<void> {
    let ticket: Ticket;
    try {
      ticket = await fetchTicket();
    } catch {
      if (this.stopped) return;
      handlers.onClose("ticket");
      this.retryTimer = setTimeout(() => void this.connect(handlers), 5000);
      return;
    }
    if (this.stopped) return;

    const client = new Client({
      brokerURL: ticket.url,
      connectHeaders: { Authorization: `Bearer ${ticket.token}` },
      reconnectDelay: 1000,
      maxReconnectDelay: 30_000,
      reconnectTimeMode: ReconnectionTimeMode.EXPONENTIAL,
      heartbeatIncoming: 10_000,
      heartbeatOutgoing: 10_000,
      connectionTimeout: 8000,
      beforeConnect: async (c) => {
        try {
          const fresh = await fetchTicket();
          c.brokerURL = fresh.url;
          c.connectHeaders = { Authorization: `Bearer ${fresh.token}` };
        } catch {
          /* 이전 자격 증명으로 시도 */
        }
      },
      onConnect: () => {
        handlers.onOpen();
        (Object.keys(STOMP_DESTINATIONS) as Topic[]).forEach((topic) => {
          client.subscribe(STOMP_DESTINATIONS[topic], (message) => {
            try {
              const event = decodeEvent(topic, JSON.parse(message.body));
              if (event) handlers.onEvent(event);
            } catch {
              /* 잘못된 JSON 은 무시 */
            }
          });
        });
      },
      onStompError: () => handlers.onClose("stomp-error"),
      onWebSocketClose: () => handlers.onClose("closed"),
    });
    this.client = client;
    client.activate();
  }

  stop(): void {
    this.stopped = true;
    if (this.retryTimer) clearTimeout(this.retryTimer);
    void this.client?.deactivate();
    this.client = null;
  }
}
