import type { Metadata } from "next";
import { Suspense } from "react";
import { LoginForm } from "@/features/login/LoginForm";
import { serverConfig } from "@/server/config";

export const metadata: Metadata = { title: "로그인" };
export const dynamic = "force-dynamic";

export default function LoginPage() {
  return (
    <main className="flex min-h-screen items-center justify-center p-4">
      <div className="w-full max-w-sm rounded-md border border-border bg-surface p-6 shadow-sm">
        <h1 className="text-lg font-bold">SmartFactory 운영 콘솔</h1>
        <p className="mb-4 text-sm text-muted">스마트태그 차량 위치·생산·품질 통합 관제</p>
        <Suspense>
          <LoginForm mode={serverConfig.mode} />
        </Suspense>
      </div>
    </main>
  );
}
