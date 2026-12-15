"use client";

import clsx from "clsx";
import { useAtomValue } from "jotai";
import type { ButtonHTMLAttributes, ReactNode } from "react";
import { formatAge, freshnessOf, type Freshness, type FreshnessPolicy } from "@/domain/time";
import type { EquipmentStatus } from "@/domain/schemas";
import { nowAtom } from "@/realtime/store";

export type Tone = "normal" | "ok" | "caution" | "warning" | "critical" | "offline" | "accent";

const TONE_TEXT: Record<Tone, string> = {
  normal: "text-normal",
  ok: "text-ok",
  caution: "text-caution",
  warning: "text-warning",
  critical: "text-critical",
  offline: "text-offline",
  accent: "text-accent",
};

const TONE_BORDER: Record<Tone, string> = {
  normal: "border-border",
  ok: "border-ok",
  caution: "border-caution",
  warning: "border-warning",
  critical: "border-critical",
  offline: "border-offline",
  accent: "border-accent",
};

export function Card({
  title,
  actions,
  children,
  className,
  stale,
  "data-testid": testId,
}: {
  title?: ReactNode;
  actions?: ReactNode;
  children: ReactNode;
  className?: string;
  stale?: boolean;
  "data-testid"?: string;
}) {
  return (
    <section
      data-testid={testId}
      className={clsx("rounded-md border border-border bg-surface p-3 shadow-sm", stale && "sf-stale", className)}
    >
      {(title || actions) && (
        <header className="mb-2 flex items-center justify-between gap-2">
          {title && <h2 className="text-sm font-semibold text-text">{title}</h2>}
          {actions && <div className="flex items-center gap-2">{actions}</div>}
        </header>
      )}
      {children}
    </section>
  );
}

export function Badge({ tone = "normal", children, className }: { tone?: Tone; children: ReactNode; className?: string }) {
  return (
    <span
      className={clsx(
        "inline-flex items-center gap-1 rounded border px-1.5 py-0.5 text-xs font-medium",
        TONE_TEXT[tone],
        TONE_BORDER[tone],
        className,
      )}
    >
      {children}
    </span>
  );
}

export function Button({
  variant = "secondary",
  size = "md",
  className,
  ...props
}: ButtonHTMLAttributes<HTMLButtonElement> & { variant?: "primary" | "secondary" | "danger" | "ghost"; size?: "sm" | "md" | "lg" }) {
  return (
    <button
      type="button"
      {...props}
      className={clsx(
        "inline-flex items-center justify-center gap-1 rounded font-medium transition-colors disabled:cursor-not-allowed disabled:opacity-50",
        size === "sm" && "px-2 py-1 text-xs",
        size === "md" && "px-3 py-1.5 text-sm",
        size === "lg" && "min-h-14 px-5 py-3 text-lg",
        variant === "primary" && "bg-accent text-white hover:brightness-110",
        variant === "secondary" && "border border-border bg-surface-2 text-text hover:brightness-95",
        variant === "danger" && "bg-critical text-white hover:brightness-110",
        variant === "ghost" && "text-muted hover:text-text",
        className,
      )}
    />
  );
}

const LAMP: Record<EquipmentStatus, { label: string; tone: Tone; shape: string }> = {
  RUN: { label: "가동", tone: "normal", shape: "rounded-full bg-normal" },
  STOP: { label: "정지", tone: "caution", shape: "rounded-none border-2 border-caution bg-transparent" },
  ALARM: { label: "알람", tone: "critical", shape: "sf-blink bg-critical [clip-path:polygon(50%_0,100%_100%,0_100%)]" },
  UNKNOWN: { label: "미확인", tone: "offline", shape: "rounded-full border-2 border-dashed border-offline bg-transparent" },
};

/** 설비 상태등: 색 + 모양(원/사각/삼각) + 글자를 함께 표시한다. */
export function StatusLamp({ status, size = 14 }: { status: EquipmentStatus; size?: number }) {
  const lamp = LAMP[status];
  return (
    <span className={clsx("inline-flex items-center gap-1.5 font-medium", TONE_TEXT[lamp.tone])} role="status" aria-label={`상태 ${lamp.label}`}>
      <span aria-hidden className={clsx("inline-block", lamp.shape)} style={{ width: size, height: size }} />
      {lamp.label}
    </span>
  );
}

const FRESHNESS: Record<Freshness, { label: string; tone: Tone }> = {
  live: { label: "LIVE", tone: "ok" },
  delayed: { label: "지연", tone: "caution" },
  stale: { label: "끊김", tone: "critical" },
  none: { label: "수신 없음", tone: "offline" },
};

export function useFreshness(lastAt: number | null | undefined): Freshness {
  const now = useAtomValue(nowAtom);
  return freshnessOf(lastAt, now);
}

/** 데이터 나이 배지: 마지막 수신 후 경과 시간과 신뢰 상태(LIVE/지연/끊김). */
export function DataAge({ lastAt, compact, policy }: { lastAt: number | null | undefined; compact?: boolean; policy?: FreshnessPolicy }) {
  const now = useAtomValue(nowAtom);
  const f = freshnessOf(lastAt, now, policy);
  const info = FRESHNESS[f];
  return (
    <Badge tone={info.tone} className="whitespace-nowrap">
      <span aria-hidden>{f === "live" ? "●" : f === "stale" ? "✕" : "○"}</span>
      {info.label}
      {!compact && f !== "none" && f !== "live" && <span className="text-muted">· {formatAge(lastAt, now)}</span>}
    </Badge>
  );
}

export function KpiTile({
  label,
  value,
  unit,
  hint,
  tone = "normal",
  stale,
  testId,
}: {
  label: string;
  value: ReactNode;
  unit?: string;
  hint?: ReactNode;
  tone?: Tone;
  stale?: boolean;
  testId?: string;
}) {
  return (
    <div
      data-testid={testId}
      className={clsx("rounded-md border bg-surface p-3", tone === "normal" ? "border-border" : TONE_BORDER[tone], stale && "sf-stale")}
    >
      <div className="text-xs text-muted">{label}</div>
      <div className={clsx("mt-1 text-3xl font-bold leading-none", tone === "normal" ? "text-text" : TONE_TEXT[tone])}>
        {value}
        {unit && <span className="ml-1 text-base font-medium text-muted">{unit}</span>}
      </div>
      {hint && <div className="mt-1 text-xs text-muted">{hint}</div>}
    </div>
  );
}

export function PageHeader({ title, description, actions }: { title: string; description?: string; actions?: ReactNode }) {
  return (
    <div className="mb-3 flex flex-wrap items-end justify-between gap-2">
      <div>
        <h1 className="text-lg font-bold">{title}</h1>
        {description && <p className="text-sm text-muted">{description}</p>}
      </div>
      {actions && <div className="flex flex-wrap items-center gap-2">{actions}</div>}
    </div>
  );
}

export function QueryState({
  isLoading,
  error,
  children,
}: {
  isLoading: boolean;
  error: unknown;
  children: ReactNode;
}) {
  if (isLoading) return <div className="py-6 text-center text-sm text-muted">불러오는 중…</div>;
  if (error)
    return (
      <div role="alert" className="rounded border border-critical p-3 text-sm text-critical">
        {error instanceof Error ? error.message : "조회에 실패했습니다."}
      </div>
    );
  return <>{children}</>;
}

export const inputClass =
  "rounded border border-border bg-surface px-2 py-1.5 text-sm text-text placeholder:text-muted disabled:opacity-50";

export function Field({ label, children, className }: { label: string; children: ReactNode; className?: string }) {
  return (
    <label className={clsx("flex flex-col gap-1 text-xs text-muted", className)}>
      {label}
      {children}
    </label>
  );
}
