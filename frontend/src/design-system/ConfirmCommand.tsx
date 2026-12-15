"use client";

import * as Dialog from "@radix-ui/react-dialog";
import { useId, useState, type ReactNode } from "react";
import { Button, inputClass } from "./index";

/**
 * 제어 명령 2단계 확인: 내용 확인 → (사유 입력) → 확인 체크 → 실행.
 * 데이터가 오래됐거나 권한이 없으면 disabledReason 과 함께 비활성화된다.
 */
export function ConfirmCommand({
  label,
  title,
  description,
  requireReason = false,
  disabled = false,
  disabledReason,
  variant = "secondary",
  onConfirm,
}: {
  label: ReactNode;
  title: string;
  description: ReactNode;
  requireReason?: boolean;
  disabled?: boolean;
  disabledReason?: string;
  variant?: "primary" | "secondary" | "danger";
  onConfirm: (reason: string) => Promise<unknown>;
}) {
  const [open, setOpen] = useState(false);
  const [reason, setReason] = useState("");
  const [checked, setChecked] = useState(false);
  const [pending, setPending] = useState(false);
  const [error, setError] = useState<string | null>(null);
  const reasonId = useId();

  const reset = () => {
    setReason("");
    setChecked(false);
    setError(null);
    setPending(false);
  };

  const canSubmit = checked && (!requireReason || reason.trim().length >= 4) && !pending;

  const submit = async () => {
    setPending(true);
    setError(null);
    try {
      await onConfirm(reason.trim());
      setOpen(false);
      reset();
    } catch (e) {
      setError(e instanceof Error ? e.message : "명령 실행에 실패했습니다.");
      setPending(false);
    }
  };

  return (
    <Dialog.Root
      open={open}
      onOpenChange={(o) => {
        setOpen(o);
        if (!o) reset();
      }}
    >
      <Dialog.Trigger asChild>
        <Button size="sm" variant={variant} disabled={disabled} title={disabled ? disabledReason : undefined}>
          {label}
        </Button>
      </Dialog.Trigger>
      <Dialog.Portal>
        <Dialog.Overlay className="fixed inset-0 z-40 bg-black/40" />
        <Dialog.Content className="fixed left-1/2 top-1/2 z-50 w-[min(92vw,440px)] -translate-x-1/2 -translate-y-1/2 rounded-md border border-border bg-surface p-4 text-text shadow-lg">
          <Dialog.Title className="text-base font-bold">{title}</Dialog.Title>
          <Dialog.Description asChild>
            <div className="mt-2 text-sm text-muted">{description}</div>
          </Dialog.Description>
          {requireReason && (
            <div className="mt-3 flex flex-col gap-1 text-xs text-muted">
              <label htmlFor={reasonId}>사유 (4자 이상, 감사 기록용)</label>
              <textarea
                id={reasonId}
                className={`${inputClass} min-h-16`}
                value={reason}
                onChange={(e) => setReason(e.target.value)}
                maxLength={200}
              />
            </div>
          )}
          <label className="mt-3 flex items-center gap-2 text-sm">
            <input type="checkbox" checked={checked} onChange={(e) => setChecked(e.target.checked)} />
            내용을 확인했으며 실행합니다.
          </label>
          {error && (
            <p role="alert" className="mt-2 text-sm text-critical">
              {error}
            </p>
          )}
          <div className="mt-4 flex justify-end gap-2">
            <Dialog.Close asChild>
              <Button>취소</Button>
            </Dialog.Close>
            <Button variant={variant === "danger" ? "danger" : "primary"} disabled={!canSubmit} onClick={submit}>
              {pending ? "실행 중…" : "실행"}
            </Button>
          </div>
        </Dialog.Content>
      </Dialog.Portal>
    </Dialog.Root>
  );
}
