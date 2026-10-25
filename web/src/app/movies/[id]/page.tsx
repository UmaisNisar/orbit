import type { Metadata } from "next";
import { TitlePage } from "@/components/TitlePage";
import { api } from "@/lib/api";

export async function generateMetadata({ params }: PageProps<"/movies/[id]">): Promise<Metadata> {
  const res = await api.title((await params).id);
  return res.ok ? { title: res.data.title.name, description: res.data.title.overview ?? undefined } : { title: "Film" };
}

export default async function Page({ params }: PageProps<"/movies/[id]">) {
  return <TitlePage kind="movie" id={(await params).id} />;
}
