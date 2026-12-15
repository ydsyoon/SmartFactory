import type { Metadata } from "next";
import { Terminal } from "@/features/terminal/Terminal";

export const metadata: Metadata = { title: "현장 단말" };

export default function TerminalPage() {
  return <Terminal />;
}
