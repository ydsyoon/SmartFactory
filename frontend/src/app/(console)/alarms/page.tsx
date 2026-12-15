import type { Metadata } from "next";
import { Alarms } from "@/features/alarms/Alarms";

export const metadata: Metadata = { title: "알람 센터" };

export default function AlarmsPage() {
  return <Alarms />;
}
