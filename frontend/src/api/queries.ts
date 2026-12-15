"use client";

import { useMutation, useQuery, useQueryClient, type QueryKey } from "@tanstack/react-query";
import { z } from "zod";
import {
  Alarm,
  Defect,
  DwellStat,
  EquipmentView,
  IfMessageLog,
  InspectionResult,
  Inventory,
  JudgeOutcome,
  LocationMessage,
  ProcessResult,
  QualityKpi,
  Session,
  TagView,
  VehicleLocation,
  WorkOrder,
} from "@/domain/schemas";
import { apiGet, apiSend } from "./client";
import { queryKeys } from "./keys";

export { queryKeys };

export function useSession() {
  return useQuery({
    queryKey: queryKeys.session,
    queryFn: async () => {
      const res = await fetch("/api/session", { cache: "no-store" });
      if (!res.ok) return null;
      return Session.parse(await res.json());
    },
    staleTime: 60_000,
  });
}

export function hasRole(session: Session | null | undefined, role: "ADMIN" | "OPERATOR"): boolean {
  return !!session?.roles.includes(role);
}

export const useEquipments = () =>
  useQuery({ queryKey: queryKeys.equipments, queryFn: () => apiGet("equipments/status", z.array(EquipmentView)) });

export const useAlarms = (ackYn?: "Y" | "N", limit = 200) =>
  useQuery({
    queryKey: queryKeys.alarms(ackYn, limit),
    queryFn: () => apiGet("alarms", z.array(Alarm), { ackYn, limit }),
    refetchInterval: 30_000,
  });

export const useTags = () => useQuery({ queryKey: queryKeys.tags, queryFn: () => apiGet("tags", z.array(TagView)) });

export const useVehicleLocation = (vin: string | null) =>
  useQuery({
    queryKey: queryKeys.vehicleLocation(vin ?? ""),
    queryFn: () => apiGet(`vehicles/${encodeURIComponent(vin!)}/location`, VehicleLocation),
    enabled: !!vin,
    retry: false,
  });

export const useVehicleHistory = (vin: string | null, from: string, to: string) =>
  useQuery({
    queryKey: queryKeys.vehicleHistory(vin ?? "", from, to),
    queryFn: () => apiGet(`vehicles/${encodeURIComponent(vin!)}/history`, z.array(LocationMessage), { from, to }),
    enabled: !!vin && !!from && !!to,
    retry: false,
  });

export const useWorkOrders = (date: string) =>
  useQuery({ queryKey: queryKeys.workOrders(date), queryFn: () => apiGet("work-orders", z.array(WorkOrder), { planDate: date }) });

export const useProcessResults = (date: string) =>
  useQuery({
    queryKey: queryKeys.processResults(date),
    queryFn: () => apiGet("process-results", z.array(ProcessResult), { date }),
  });

export const useDefects = (date: string, status?: "OPEN" | "REPAIRED") =>
  useQuery({ queryKey: queryKeys.defects(date, status), queryFn: () => apiGet("defects", z.array(Defect), { date, status }) });

export const useInventories = () =>
  useQuery({ queryKey: queryKeys.inventories, queryFn: () => apiGet("inventories", z.array(Inventory), { location: "YARD" }) });

export const useDwell = (date: string) =>
  useQuery({ queryKey: queryKeys.dwell(date), queryFn: () => apiGet("kpi/dwell", z.array(DwellStat), { date }) });

export const useQuality = (date: string) =>
  useQuery({ queryKey: queryKeys.quality(date), queryFn: () => apiGet("kpi/quality", QualityKpi, { date }) });

export const useIfLogs = (status?: string) =>
  useQuery({
    queryKey: queryKeys.ifLogs(status),
    queryFn: () => apiGet("interfaces/logs", z.array(IfMessageLog), { status, limit: 300 }),
  });

export const useInspections = (date: string, period?: "DAILY" | "WEEKLY") =>
  useQuery({
    queryKey: queryKeys.inspections(date, period),
    queryFn: () => apiGet("inspections", z.array(InspectionResult), { date, period }),
  });

function useInvalidatingMutation<TVars, TResult>(
  fn: (vars: TVars) => Promise<TResult>,
  invalidate: QueryKey[],
) {
  const client = useQueryClient();
  return useMutation({
    mutationFn: fn,
    onSettled: () => Promise.all(invalidate.map((queryKey) => client.invalidateQueries({ queryKey }))),
  });
}

export const useAckAlarm = () =>
  useInvalidatingMutation((alarmId: number) => apiSend("PATCH", `alarms/${alarmId}/ack`), [["alarms"]]);

export const useResendInterface = () =>
  useInvalidatingMutation((ifId: number) => apiSend("POST", `interfaces/${ifId}/resend`), [["interfaces"]]);

export const useRepairDefect = () =>
  useInvalidatingMutation((defectId: number) => apiSend("PATCH", `defects/${defectId}/repair`), [["defects"], ["kpi"]]);

export const useShipVehicle = () =>
  useInvalidatingMutation((vin: string) => apiSend("POST", `inventories/${encodeURIComponent(vin)}/ship`), [
    ["inventories"],
    ["work-orders"],
  ]);

export interface JudgeInput {
  vin: string;
  result: "OK" | "NG";
  defectCode?: string | null;
}

export const judgeRequest = (input: JudgeInput) =>
  apiSend("POST", "process-results/judge", { body: input, schema: JudgeOutcome });

export const useJudge = () => useInvalidatingMutation(judgeRequest, [["defects"], ["kpi"], ["process-results"]]);

export const useMapTag = () =>
  useInvalidatingMutation(
    ({ tagId, vin }: { tagId: string; vin: string }) =>
      apiSend("POST", `tags/${encodeURIComponent(tagId)}/map`, { body: { vin } }),
    [["tags"]],
  );

export const useUnmapTag = () =>
  useInvalidatingMutation((tagId: string) => apiSend("DELETE", `tags/${encodeURIComponent(tagId)}/map`), [["tags"]]);

export const useRegisterTag = () =>
  useInvalidatingMutation(
    (input: { tagId: string; tagType: "UWB" | "RFID"; battery: number }) => apiSend("POST", "tags", { body: input }),
    [["tags"]],
  );

export const useRunInspection = () =>
  useInvalidatingMutation(
    (type: "DAILY" | "WEEKLY") => apiSend("POST", "inspections/run", { query: { type } }),
    [["inspections"]],
  );
