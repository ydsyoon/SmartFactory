import type { Metadata } from "next";
import { Inspections } from "@/features/inspections/Inspections";

export const metadata: Metadata = { title: "점검 센터" };

export default function InspectionsPage() {
  return <Inspections />;
}
