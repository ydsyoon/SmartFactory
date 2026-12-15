import type { Metadata } from "next";
import { Equipment } from "@/features/equipment/Equipment";

export const metadata: Metadata = { title: "설비" };

export default function EquipmentPage() {
  return <Equipment />;
}
