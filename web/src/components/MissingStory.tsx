"use client";

import Link from "next/link";
import { EmptyState, Kicker, WhyItMatters } from "@/components/ui";
import { useSaved } from "@/lib/client-store";
import type { Category } from "@/lib/types";

/** A story that has aged out of ORBIT's window: show the reader's saved copy if they kept one. */
export function MissingStory({ id, category }: { id: string; category: Category }) {
  const saved = useSaved().find((s) => s.id === id);
  if (saved?.type === "story") {
    const s = saved.story;
    return (
      <article className="mx-auto max-w-[44rem] pt-2 lg:pt-10">
        <p className="mb-6 rounded-xl bg-warn-soft px-4 py-3 text-[0.9rem] text-warn">
          This story has left ORBIT’s window. You’re reading the copy you saved on {new Date(saved.savedAt).toLocaleDateString()}.
        </p>
        <Kicker category={s.category} topics={s.topics} />
        <h1 className="t-display-l mt-3">{s.headline}</h1>
        <p className="t-body-serif mt-6">{s.summary}</p>
        {s.whyItMatters && <WhyItMatters text={s.whyItMatters} className="mt-6" />}
      </article>
    );
  }
  return (
    <EmptyState
      title="This story is no longer in ORBIT"
      action={<Link href={`/${category}`} className="press inline-flex h-11 items-center rounded-full bg-surface px-5 font-medium">See today’s stories</Link>}
    >
      <p>Stories leave ORBIT about three weeks after their last report. Save a story to keep a copy on this device.</p>
    </EmptyState>
  );
}
