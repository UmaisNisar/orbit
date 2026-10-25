"use client";

import Link from "next/link";
import { EmptyState } from "@/components/ui";
import { useSaved } from "@/lib/client-store";

/** A trend that has left ORBIT: show the reader's saved copy if they kept one. */
export function MissingTrend({ id }: { id: string }) {
  const saved = useSaved().find((s) => s.id === id);
  if (saved?.type === "trend") {
    const t = saved.trend;
    return (
      <article className="max-w-[44rem] pt-2 lg:pt-10">
        <p className="mb-6 rounded-xl bg-warn-soft px-4 py-3 text-[0.9rem] text-warn">
          This trend has left ORBIT. You’re reading the copy you saved on {new Date(saved.savedAt).toLocaleDateString()}.
        </p>
        <h1 className="t-trend text-[2.4rem] leading-tight">{t.name}</h1>
        <p className="t-body-serif mt-5">{t.summary}</p>
      </article>
    );
  }
  return (
    <EmptyState
      title="This trend is no longer in ORBIT"
      action={<Link href="/culture" className="press inline-flex h-11 items-center rounded-full bg-surface px-5 font-medium">What’s online now</Link>}
    >
      <p>Trends leave ORBIT a few weeks after the last report. Save one to keep its explanation on this device.</p>
    </EmptyState>
  );
}
