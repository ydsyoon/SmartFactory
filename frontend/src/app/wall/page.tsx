import type { Metadata } from "next";
import { Wall } from "@/features/wall/Wall";

export const metadata: Metadata = { title: "관제 벽" };

export default function WallPage() {
  return <Wall />;
}
