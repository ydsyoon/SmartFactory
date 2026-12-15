import type { Metadata } from "next";
import { Mes } from "@/features/mes/Mes";

export const metadata: Metadata = { title: "MES 생산" };

export default function MesPage() {
  return <Mes />;
}
