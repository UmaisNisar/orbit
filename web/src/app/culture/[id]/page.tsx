import type { Metadata } from "next";
import { TrendPage } from "@/components/TrendPage";
import { api } from "@/lib/api";

export async function generateMetadata({ params }: PageProps<"/culture/[id]">): Promise<Metadata> {
  const res = await api.trend((await params).id);
  return res.ok ? { title: res.data.trend.name, description: res.data.trend.summary } : { title: "Internet Culture" };
}

export default async function Page({ params }: PageProps<"/culture/[id]">) {
  return <TrendPage id={(await params).id} />;
}
