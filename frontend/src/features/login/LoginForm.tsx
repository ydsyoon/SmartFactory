"use client";

import { useQueryClient } from "@tanstack/react-query";
import { useRouter, useSearchParams } from "next/navigation";
import { useState, type FormEvent } from "react";
import { Button, Field, inputClass } from "@/design-system";

export function LoginForm({ mode }: { mode: "live" | "demo" }) {
  const router = useRouter();
  const params = useSearchParams();
  const queryClient = useQueryClient();
  const [username, setUsername] = useState(mode === "demo" ? "admin" : "");
  const [password, setPassword] = useState(mode === "demo" ? "demo" : "");
  const [error, setError] = useState<string | null>(null);
  const [pending, setPending] = useState(false);

  const submit = async (e: FormEvent) => {
    e.preventDefault();
    setPending(true);
    setError(null);
    const res = await fetch("/api/session", {
      method: "POST",
      headers: { "content-type": "application/json" },
      body: JSON.stringify({ username, password }),
    }).catch(() => null);
    if (!res?.ok) {
      const body = (await res?.json().catch(() => null)) as { detail?: string } | null;
      setError(body?.detail ?? "로그인에 실패했습니다.");
      setPending(false);
      return;
    }
    queryClient.clear();
    const next = params.get("next");
    router.replace(next && next.startsWith("/") && !next.startsWith("//") ? next : "/");
  };

  return (
    <form onSubmit={submit} className="flex flex-col gap-3" aria-label="로그인">
      <Field label="아이디">
        <input className={inputClass} value={username} onChange={(e) => setUsername(e.target.value)} autoComplete="username" required />
      </Field>
      <Field label="비밀번호">
        <input
          className={inputClass}
          type="password"
          value={password}
          onChange={(e) => setPassword(e.target.value)}
          autoComplete="current-password"
          required
        />
      </Field>
      {error && (
        <p role="alert" className="text-sm text-critical">
          {error}
        </p>
      )}
      <Button type="submit" variant="primary" disabled={pending}>
        {pending ? "로그인 중…" : "로그인"}
      </Button>
      {mode === "demo" && (
        <p className="text-xs text-muted">
          데모 모드: 백엔드 없이 내장 시뮬레이터로 동작합니다. 계정 <b>admin/demo</b>(관리자) 또는 <b>operator/demo</b>(운영자)
        </p>
      )}
    </form>
  );
}
