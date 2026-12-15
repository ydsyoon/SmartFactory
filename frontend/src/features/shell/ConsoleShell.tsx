"use client";

import clsx from "clsx";
import Link from "next/link";
import { usePathname, useRouter } from "next/navigation";
import { useEffect, useMemo, type ReactNode } from "react";
import { useQueryClient } from "@tanstack/react-query";
import { useAtomValue } from "jotai";
import { useSession } from "@/api/queries";
import { isFlood } from "@/domain/alarms";
import { Button } from "@/design-system";
import { useMergedAlarms } from "@/realtime/hooks";
import { nowAtom } from "@/realtime/store";
import { ConnectionStatus } from "./ConnectionStatus";
import { useUiStore } from "./uiStore";

const NAV = [
  { href: "/", label: "공장 현황" },
  { href: "/tracking", label: "차량 위치추적" },
  { href: "/tags", label: "스마트태그" },
  { href: "/interfaces", label: "인터페이스 관제" },
  { href: "/mes", label: "MES 생산" },
  { href: "/quality", label: "품질" },
  { href: "/equipment", label: "설비" },
  { href: "/inspections", label: "점검 센터" },
  { href: "/alarms", label: "알람 센터" },
  { href: "/twin", label: "3D 트윈" },
];

const MODES = [
  { href: "/wall", label: "관제 벽 모드" },
  { href: "/terminal", label: "현장 단말 모드" },
];

function AlarmFloodBanner() {
  const { alarms } = useMergedAlarms(100);
  const now = useAtomValue(nowAtom);
  const flood = useMemo(
    () => isFlood(alarms.filter((a) => !a.acked).map((a) => ({ source: a.source, at: a.at })), now || alarms[0]?.at || 0),
    [alarms, now],
  );
  if (!flood) return null;
  return (
    <div role="alert" className="border-b border-critical bg-critical px-4 py-1.5 text-sm font-semibold text-white">
      알람 폭주 감지: 최근 10분간 미확인 알람이 10건을 넘었습니다. 알람 센터에서 원인별 묶음 보기를 확인하세요.{" "}
      <Link href="/alarms" className="underline">
        알람 센터로
      </Link>
    </div>
  );
}

export function ConsoleShell({ children }: { children: ReactNode }) {
  const pathname = usePathname();
  const router = useRouter();
  const queryClient = useQueryClient();
  const { data: session } = useSession();
  const theme = useUiStore((s) => s.theme);
  const setTheme = useUiStore((s) => s.setTheme);

  useEffect(() => {
    document.documentElement.dataset.theme = theme;
  }, [theme]);

  const logout = async () => {
    await fetch("/api/session", { method: "DELETE" });
    queryClient.clear();
    router.replace("/login");
  };

  const current = NAV.find((n) => (n.href === "/" ? pathname === "/" : pathname.startsWith(n.href)))?.href ?? "/";

  return (
    <div className="flex min-h-screen">
      <nav aria-label="주 메뉴" className="sticky top-0 hidden h-screen w-48 shrink-0 flex-col border-r border-border bg-surface md:flex">
        <div className="px-4 py-3">
          <div className="text-sm font-bold">SmartFactory</div>
          <div className="text-xs text-muted">스마트태그 운영 콘솔</div>
        </div>
        <ul className="flex-1 space-y-0.5 px-2">
          {NAV.map((n) => (
            <li key={n.href}>
              <Link
                href={n.href}
                aria-current={current === n.href ? "page" : undefined}
                className={clsx(
                  "block rounded px-2 py-1.5 text-sm",
                  current === n.href ? "bg-surface-2 font-semibold text-text" : "text-muted hover:bg-surface-2 hover:text-text",
                )}
              >
                {n.label}
              </Link>
            </li>
          ))}
        </ul>
        <ul className="space-y-0.5 border-t border-border px-2 py-2">
          {MODES.map((n) => (
            <li key={n.href}>
              <Link href={n.href} className="block rounded px-2 py-1 text-xs text-muted hover:text-text">
                {n.label} ↗
              </Link>
            </li>
          ))}
        </ul>
      </nav>
      <div className="flex min-w-0 flex-1 flex-col">
        <header className="sticky top-0 z-20 flex flex-wrap items-center justify-between gap-2 border-b border-border bg-surface px-4 py-2">
          <div className="flex items-center gap-3">
            <select
              aria-label="화면 이동"
              className="rounded border border-border bg-surface px-2 py-1 text-sm md:hidden"
              value={current}
              onChange={(e) => router.push(e.target.value)}
            >
              {NAV.map((n) => (
                <option key={n.href} value={n.href}>
                  {n.label}
                </option>
              ))}
            </select>
            <span className="hidden text-sm text-muted sm:inline">울산 1공장</span>
            <ConnectionStatus />
            {session?.mode === "demo" && (
              <span className="rounded bg-accent px-1.5 py-0.5 text-xs font-semibold text-white" data-testid="demo-badge">
                DEMO
              </span>
            )}
          </div>
          <div className="flex items-center gap-2 text-sm">
            <Button size="sm" variant="ghost" onClick={() => setTheme(theme === "dark" ? "light" : "dark")}>
              {theme === "dark" ? "주간 테마" : "야간 테마"}
            </Button>
            {session && (
              <span className="text-muted" data-testid="current-user">
                {session.username} ({session.roles.join(", ")})
              </span>
            )}
            <Button size="sm" onClick={logout}>
              로그아웃
            </Button>
          </div>
        </header>
        <AlarmFloodBanner />
        <main className="min-w-0 flex-1 p-4">{children}</main>
      </div>
    </div>
  );
}
