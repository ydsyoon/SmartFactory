import { dehydrate, HydrationBoundary, QueryClient } from "@tanstack/react-query";
import { z } from "zod";
import { queryKeys } from "@/api/keys";
import { EquipmentView, QualityKpi } from "@/domain/schemas";
import { kstToday } from "@/domain/time";
import { Overview } from "@/features/overview/Overview";
import { coreFetch } from "@/server/coreFetch";
import { getServerSession } from "@/server/session";

export const dynamic = "force-dynamic";

/** 서버에서 설비·품질 스냅샷을 미리 채워 첫 화면부터 값이 보이게 한다(실시간은 클라이언트가 이어받음). */
export default async function OverviewPage() {
  const session = await getServerSession();
  const queryClient = new QueryClient();
  if (session) {
    const today = kstToday();
    const [equipments, quality] = await Promise.all([
      coreFetch(session, "/api/equipments/status"),
      coreFetch(session, "/api/kpi/quality", { date: today }),
    ]);
    const eq = z.array(EquipmentView).safeParse(equipments);
    const qk = QualityKpi.safeParse(quality);
    if (eq.success) queryClient.setQueryData(queryKeys.equipments, eq.data);
    if (qk.success) queryClient.setQueryData(queryKeys.quality(today), qk.data);
  }
  return (
    <HydrationBoundary state={dehydrate(queryClient)}>
      <Overview />
    </HydrationBoundary>
  );
}
