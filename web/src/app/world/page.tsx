import type { Metadata } from "next";
import { SectionFeed } from "@/components/SectionFeed";

export const metadata: Metadata = { title: "World" };

export default async function WorldPage({ searchParams }: PageProps<"/world">) {
  return <SectionFeed category="world" searchParams={await searchParams} />;
}
