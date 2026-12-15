import { redirect } from "next/navigation";
import type { ReactNode } from "react";
import { ConsoleShell } from "@/features/shell/ConsoleShell";
import { RealtimeProvider } from "@/realtime/RealtimeProvider";
import { serverConfig } from "@/server/config";
import { getServerSession } from "@/server/session";

export default async function ConsoleLayout({ children }: { children: ReactNode }) {
  const session = await getServerSession();
  if (!session) redirect("/login");
  return (
    <RealtimeProvider mode={serverConfig.mode}>
      <ConsoleShell>{children}</ConsoleShell>
    </RealtimeProvider>
  );
}
