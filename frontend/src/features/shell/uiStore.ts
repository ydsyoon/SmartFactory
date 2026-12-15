"use client";

import { create } from "zustand";
import { persist } from "zustand/middleware";

interface UiState {
  theme: "light" | "dark";
  voiceAlerts: boolean;
  /** 보류(shelving)된 알람 key → 해제 시각(ms) */
  shelved: Record<string, number>;
  setTheme(theme: "light" | "dark"): void;
  setVoiceAlerts(on: boolean): void;
  shelve(key: string, minutes: number): void;
  unshelve(key: string): void;
  setShelved(shelved: Record<string, number>): void;
}

export const useUiStore = create<UiState>()(
  persist(
    (set) => ({
      theme: "light",
      voiceAlerts: false,
      shelved: {},
      setTheme: (theme) => {
        document.documentElement.dataset.theme = theme;
        try {
          localStorage.setItem("sf-theme", theme);
        } catch {
          /* 저장 불가 환경 */
        }
        set({ theme });
      },
      setVoiceAlerts: (voiceAlerts) => set({ voiceAlerts }),
      shelve: (key, minutes) => set((s) => ({ shelved: { ...s.shelved, [key]: Date.now() + minutes * 60_000 } })),
      unshelve: (key) =>
        set((s) => {
          const next = { ...s.shelved };
          delete next[key];
          return { shelved: next };
        }),
      setShelved: (shelved) => set({ shelved }),
    }),
    { name: "sf-ui", partialize: (s) => ({ theme: s.theme, voiceAlerts: s.voiceAlerts, shelved: s.shelved }) },
  ),
);
