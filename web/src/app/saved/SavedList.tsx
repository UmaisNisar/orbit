"use client";

import Link from "next/link";
import { useState } from "react";
import { IconBookmark, IconClose } from "@/components/icons";
import { Picture } from "@/components/media";
import { storyHref } from "@/components/stories";
import { titleHref, titleMeta } from "@/components/titles";
import { trendHref } from "@/components/trends";
import { CATEGORY_LABEL } from "@/components/ui";
import { removeSaved, toast, useSaved, useWatchStatus, type SavedItem, type WatchStatus } from "@/lib/client-store";

const FILTERS = [
  { key: "all", label: "All" },
  { key: "story", label: "Stories" },
  { key: "movie", label: "Films" },
  { key: "tv", label: "Series" },
  { key: "trend", label: "Culture" },
] as const;

const WATCH_LABEL: Record<WatchStatus, string> = { interested: "Interested", watching: "Watching", watched: "Watched" };

export function SavedList() {
  const saved = useSaved();
  const watch = useWatchStatus();
  const [filter, setFilter] = useState<(typeof FILTERS)[number]["key"]>("all");
  const shown = filter === "all" ? saved : saved.filter((s) => s.type === filter);

  return (
    <>
      <div role="tablist" aria-label="Saved items" className="no-scrollbar -mx-[var(--gutter)] mb-6 flex gap-2 overflow-x-auto px-[var(--gutter)]">
        {FILTERS.map((f) => {
          const count = f.key === "all" ? saved.length : saved.filter((s) => s.type === f.key).length;
          return (
            <button
              key={f.key}
              role="tab"
              aria-selected={filter === f.key}
              onClick={() => setFilter(f.key)}
              className={`press h-9 shrink-0 rounded-full px-4 text-[0.86rem] font-medium transition-colors ${filter === f.key ? "bg-ink text-bg" : "bg-surface text-ink-2 hover:text-ink"}`}
            >
              {f.label} <span className="ml-1 opacity-60">{count}</span>
            </button>
          );
        })}
      </div>

      <div className="min-h-[50dvh]">
        {shown.length === 0 ? (
          <div className="flex min-h-[40dvh] flex-col items-center justify-center text-center">
            <IconBookmark size={36} className="text-ink-3" />
            <p className="t-display-s mt-4">{saved.length === 0 ? "Nothing saved yet" : "Nothing saved here"}</p>
            <p className="t-small mt-2 max-w-sm text-ink-2">
              Tap the bookmark on any story, film or series to keep it. Saved items stay on this device and remain readable after they leave ORBIT.
            </p>
          </div>
        ) : (
          <ul className="divide-y divide-rule border-y border-rule">
            {shown.map((item) => (
              <Row key={item.id} item={item} status={watch[item.id]} />
            ))}
          </ul>
        )}
      </div>
    </>
  );
}

function Row({ item, status }: { item: SavedItem; status?: WatchStatus }) {
  const isTrend = item.type === "trend";
  const tall = item.type === "movie" || item.type === "tv";
  const href = item.type === "story" ? storyHref(item.story) : item.type === "trend" ? trendHref(item.trend) : titleHref(item.title);
  const heading = item.type === "story" ? item.story.headline : item.type === "trend" ? item.trend.name : item.title.name;
  const kicker = item.type === "story" ? CATEGORY_LABEL[item.story.category] : item.type === "trend" ? "Internet culture" : item.type === "movie" ? "Film" : "Series";
  const sub = item.type === "story" ? item.story.summary : item.type === "trend" ? item.trend.summary : titleMeta(item.title);
  const image = item.type === "story" ? item.story.imageUrl : item.type === "trend" ? item.trend.imageUrl : item.title.posterUrl;
  const fallback = item.type === "story" ? item.story.category : item.type === "trend" ? "culture" : item.type;

  return (
    <li className="group relative flex items-start gap-4 py-4">
      <Picture
        src={image}
        alt=""
        ratio={tall ? "2 / 3" : "1 / 1"}
        fallback={fallback}
        className={`shrink-0 ${isTrend ? "rounded-[12px]" : "rounded-[8px]"} ${tall ? "w-14 md:w-16" : "w-16 md:w-20"}`}
        sizes="80px"
      />
      <div className="min-w-0 flex-1">
        <p className="t-kicker flex gap-2 text-ink-3">
          <span>{kicker}</span>
          {status && <span className="text-accent">{WATCH_LABEL[status]}</span>}
        </p>
        <Link href={href} className="t-headline mt-1 block font-display after:absolute after:inset-0 group-hover:text-accent">
          {heading}
        </Link>
        <p className="t-small mt-1 line-clamp-2 text-ink-2">{sub}</p>
        <p className="t-meta mt-1">Saved {new Date(item.savedAt).toLocaleDateString(undefined, { month: "short", day: "numeric" })}</p>
      </div>
      <button
        type="button"
        aria-label={`Remove ${heading} from saved`}
        onClick={() => {
          removeSaved(item.id);
          toast("Removed from Saved");
        }}
        className="press relative z-10 grid size-10 shrink-0 place-items-center rounded-full text-ink-3 hover:bg-surface hover:text-ink"
      >
        <IconClose size={18} />
      </button>
    </li>
  );
}
