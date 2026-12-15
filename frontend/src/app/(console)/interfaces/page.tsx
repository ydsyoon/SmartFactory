import type { Metadata } from "next";
import { Interfaces } from "@/features/interfaces/Interfaces";

export const metadata: Metadata = { title: "인터페이스 관제" };

export default function InterfacesPage() {
  return <Interfaces />;
}
