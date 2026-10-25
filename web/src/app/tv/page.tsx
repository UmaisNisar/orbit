import type { Metadata } from "next";
import { ScreenFeed } from "@/components/ScreenFeed";

export const metadata: Metadata = { title: "TV" };

export default async function TvPage({ searchParams }: PageProps<"/tv">) {
  const { label } = await searchParams;
  return <ScreenFeed kind="tv" label={typeof label === "string" ? label : undefined} />;
}
