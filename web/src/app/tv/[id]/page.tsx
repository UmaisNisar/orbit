import type { Metadata } from "next";
import { TitlePage } from "@/components/TitlePage";
import { api } from "@/lib/api";

export async function generateMetadata({ params }: PageProps<"/tv/[id]">): Promise<Metadata> {
  const res = await api.title((await params).id);
  return res.ok ? { title: res.data.title.name, description: res.data.title.overview ?? undefined } : { title: "TV" };
}

export default async function Page({ params }: PageProps<"/tv/[id]">) {
  return <TitlePage kind="tv" id={(await params).id} />;
}
