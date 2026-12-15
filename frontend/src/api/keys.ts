/** TanStack Query 키. 서버(초기 스냅샷)와 클라이언트가 함께 쓰므로 "use client" 모듈과 분리한다. */
export const queryKeys = {
  session: ["session"] as const,
  equipments: ["equipments"] as const,
  alarms: (ackYn?: string, limit?: number) => ["alarms", ackYn ?? "all", limit ?? 200] as const,
  tags: ["tags"] as const,
  vehicleLocation: (vin: string) => ["vehicles", vin, "location"] as const,
  vehicleHistory: (vin: string, from: string, to: string) => ["vehicles", vin, "history", from, to] as const,
  workOrders: (date: string) => ["work-orders", date] as const,
  processResults: (date: string) => ["process-results", date] as const,
  defects: (date: string, status?: string) => ["defects", date, status ?? "all"] as const,
  inventories: ["inventories"] as const,
  dwell: (date: string) => ["kpi", "dwell", date] as const,
  quality: (date: string) => ["kpi", "quality", date] as const,
  ifLogs: (status?: string) => ["interfaces", status ?? "all"] as const,
  inspections: (date: string, period?: string) => ["inspections", date, period ?? "all"] as const,
};
