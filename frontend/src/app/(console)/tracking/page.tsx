import type { Metadata } from "next";
import { Suspense } from "react";
import { Tracking } from "@/features/tracking/Tracking";

export const metadata: Metadata = { title: "차량 위치추적" };

export default function TrackingPage() {
  return (
    <Suspense>
      <Tracking />
    </Suspense>
  );
}
