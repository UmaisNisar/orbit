import { IconCulture, IconFilm, IconTech, IconToday, IconTv, IconWorld } from "@/components/icons";

export const SECTIONS = [
  { key: "world", href: "/world", label: "World", Icon: IconWorld },
  { key: "tech", href: "/tech", label: "Tech", Icon: IconTech },
  { key: "movies", href: "/movies", label: "Film", Icon: IconFilm },
  { key: "tv", href: "/tv", label: "TV", Icon: IconTv },
  { key: "culture", href: "/culture", label: "Culture", Icon: IconCulture },
] as const;

export const TODAY = { key: "today", href: "/", label: "Today", Icon: IconToday } as const;

export type SectionKey = (typeof SECTIONS)[number]["key"] | "today" | null;

export function activeSection(pathname: string): SectionKey {
  if (pathname === "/") return "today";
  const first = pathname.split("/")[1];
  return (SECTIONS.find((s) => s.key === first)?.key as SectionKey) ?? null;
}
