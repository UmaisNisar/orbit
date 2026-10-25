import type { Metadata } from "next";
import { SectionFeed } from "@/components/SectionFeed";

export const metadata: Metadata = { title: "Tech" };

export default async function TechPage({ searchParams }: PageProps<"/tech">) {
  return <SectionFeed category="tech" searchParams={await searchParams} />;
}
