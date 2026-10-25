"use client";

import { useSyncExternalStore } from "react";
import { IconBookmark, IconCheck, IconEye, IconPlay, IconPlus, IconShare } from "@/components/icons";
import {
  setWatchStatus, tick, toast, toggleSaved, useSaved, useWatchStatus, type SavedItem, type WatchStatus,
} from "@/lib/client-store";
import type { StoryCard, TitleCard, TrendCard } from "@/lib/types";

const noop = () => () => {};

export function SaveButton({ story, title, trend, variant = "pill" }: { story?: StoryCard; title?: TitleCard; trend?: TrendCard; variant?: "pill" | "icon" }) {
  const saved = useSaved();
  const id = story?.id ?? trend?.id ?? title!.id;
  const on = saved.some((s) => s.id === id);
  const label = on ? "Saved" : "Save";

  const onClick = () => {
    tick();
    const now = new Date().toISOString();
    const item: SavedItem = story
      ? { type: "story", id, savedAt: now, story }
      : trend
        ? { type: "trend", id, savedAt: now, trend }
        : { type: title!.kind, id, savedAt: now, title: title! };
    const added = toggleSaved(item);
    toast(added ? "Saved" : "Removed from Saved", added ? { label: "View", href: "/saved" } : undefined);
  };

  if (variant === "icon") {
    return (
      <button type="button" onClick={onClick} aria-pressed={on} aria-label={on ? "Remove from saved" : "Save"} className={`press grid size-11 place-items-center rounded-full ${on ? "text-accent" : "text-ink-2"}`}>
        <IconBookmark size={22} filled={on} />
      </button>
    );
  }
  return (
    <button
      type="button"
      onClick={onClick}
      aria-pressed={on}
      className={`press inline-flex h-10 items-center gap-2 rounded-full px-4 text-[0.9rem] font-medium transition-colors ${on ? "bg-accent text-accent-ink" : "bg-surface text-ink hover:bg-surface-2"}`}
    >
      <IconBookmark size={18} filled={on} />
      {label}
    </button>
  );
}

export function ShareButton({ title, path, variant = "pill" }: { title: string; path: string; variant?: "pill" | "icon" }) {
  // navigator.share only exists in some browsers; decided after hydration to avoid a mismatch.
  const canShare = useSyncExternalStore(noop, () => typeof navigator.share === "function", () => false);
  const onClick = async () => {
    tick();
    const url = new URL(path, window.location.origin).toString();
    if (canShare) {
      try {
        await navigator.share({ title, url });
      } catch {}
      return;
    }
    try {
      await navigator.clipboard.writeText(url);
      toast("Link copied");
    } catch {
      toast("Couldn’t copy the link");
    }
  };
  if (variant === "icon") {
    return (
      <button type="button" onClick={onClick} aria-label={canShare ? "Share" : "Copy link"} className="press grid size-11 place-items-center rounded-full text-ink-2">
        <IconShare size={22} />
      </button>
    );
  }
  return (
    <button type="button" onClick={onClick} className="press inline-flex h-10 items-center gap-2 rounded-full bg-surface px-4 text-[0.9rem] font-medium text-ink hover:bg-surface-2">
      <IconShare size={18} />
      {canShare ? "Share" : "Copy link"}
    </button>
  );
}

const STATUSES: { key: WatchStatus; label: string; Icon: typeof IconPlus }[] = [
  { key: "interested", label: "Interested", Icon: IconPlus },
  { key: "watching", label: "Watching", Icon: IconPlay },
  { key: "watched", label: "Watched", Icon: IconEye },
];

/** Interested / Watching / Watched for a series (or film). Tapping the active state clears it. */
export function WatchStatusControl({ title }: { title: TitleCard }) {
  const statuses = useWatchStatus();
  const saved = useSaved();
  const current = statuses[title.id];
  return (
    <div role="radiogroup" aria-label="Your status" className="grid grid-cols-3 gap-1 rounded-full bg-surface p-1">
      {STATUSES.map(({ key, label, Icon }) => {
        const on = current === key;
        return (
          <button
            key={key}
            type="button"
            role="radio"
            aria-checked={on}
            onClick={() => {
              tick();
              setWatchStatus(title.id, on ? null : key);
              // Tracking a title keeps it in Saved, so it's findable after it leaves the list.
              if (!on && !saved.some((s) => s.id === title.id)) toggleSaved({ type: title.kind, id: title.id, savedAt: new Date().toISOString(), title });
              toast(on ? "Status cleared" : `Marked as ${label.toLowerCase()}`);
            }}
            className={`press inline-flex h-10 items-center justify-center gap-1.5 rounded-full px-3 text-[0.86rem] font-medium transition-colors ${on ? "bg-accent text-accent-ink" : "text-ink-2 hover:text-ink"}`}
          >
            {on ? <IconCheck size={17} /> : <Icon size={17} />}
            {label}
          </button>
        );
      })}
    </div>
  );
}
