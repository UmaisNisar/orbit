import type { Metadata } from "next";
import { ScreenFeed } from "@/components/ScreenFeed";

export const metadata: Metadata = { title: "Film" };

export default async function MoviesPage({ searchParams }: PageProps<"/movies">) {
  const { label } = await searchParams;
  return <ScreenFeed kind="movie" label={typeof label === "string" ? label : undefined} />;
}
