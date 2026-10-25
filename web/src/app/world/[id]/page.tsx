import type { Metadata } from "next";
import { StoryPage } from "@/components/StoryPage";
import { api } from "@/lib/api";

export async function generateMetadata({ params }: PageProps<"/world/[id]">): Promise<Metadata> {
  const res = await api.story((await params).id);
  return res.ok ? { title: res.data.story.headline, description: res.data.story.summary } : { title: "Story" };
}

export default async function Page({ params }: PageProps<"/world/[id]">) {
  return <StoryPage category="world" id={(await params).id} />;
}
