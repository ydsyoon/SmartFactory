import type { Metadata } from "next";
import { Twin } from "@/features/twin/Twin";

export const metadata: Metadata = { title: "3D 트윈" };

export default function TwinPage() {
  return <Twin />;
}
