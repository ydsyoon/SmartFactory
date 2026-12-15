import { redirect } from "next/navigation";
import type { ReactNode } from "react";
import { RealtimeProvider } from "@/realtime/RealtimeProvider";
import { serverConfig } from "@/server/config";
import { getServerSession } from "@/server/session";

export default async function TerminalLayout({ children }: { children: ReactNode }) {
  if (!(await getServerSession())) redirect("/login?next=/terminal");
  return <RealtimeProvider mode={serverConfig.mode}>{children}</RealtimeProvider>;
}
