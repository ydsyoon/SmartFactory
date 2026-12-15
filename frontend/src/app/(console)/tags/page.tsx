import type { Metadata } from "next";
import { Tags } from "@/features/tags/Tags";

export const metadata: Metadata = { title: "스마트태그" };

export default function TagsPage() {
  return <Tags />;
}
