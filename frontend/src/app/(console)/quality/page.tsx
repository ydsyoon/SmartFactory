import type { Metadata } from "next";
import { Quality } from "@/features/quality/Quality";

export const metadata: Metadata = { title: "품질" };

export default function QualityPage() {
  return <Quality />;
}
