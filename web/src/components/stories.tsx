import Link from "next/link";
import { Picture } from "@/components/media";
import { Kicker, StoryMeta, WhyItMatters } from "@/components/ui";
import { ago } from "@/lib/format";
import type { StoryCard } from "@/lib/types";

export const storyHref = (s: Pick<StoryCard, "id" | "category">) => `/${s.category}/${s.id}`;

type Ctx = { now: number; tz: string };

/** The day's lead: image-led on phones, side-by-side on desktop. */
export function StoryLead({ story, now, tz, deep, eyebrow }: { story: StoryCard } & Ctx & { deep?: boolean; eyebrow?: string }) {
  return (
    <article className="hover-lift group grid gap-5 lg:grid-cols-12 lg:gap-10">
      <Link href={storyHref(story)} className="-mx-[var(--gutter)] block md:mx-0 lg:col-span-7" tabIndex={-1} aria-hidden>
        <Picture
          src={story.imageUrl}
          alt=""
          ratio="3 / 2"
          priority
          fallback={story.category}
          credit={story.imageCredit}
          className="md:rounded-[4px]"
          sizes="(min-width: 1024px) 60vw, 100vw"
        />
      </Link>
      <div className="flex flex-col lg:col-span-5 lg:pt-1">
        {eyebrow && <p className="t-kicker mb-3 text-ink-3">{eyebrow}</p>}
        <Kicker category={story.category} topics={story.topics} developing={story.developing} canada={story.canadaRelevant} className="mb-3" />
        <h2 className="t-display-l">
          <Link href={storyHref(story)} className="hover-title transition-colors">
            {story.headline}
          </Link>
        </h2>
        <p className="t-lede mt-4">{story.summary}</p>
        {story.changeNote && (
          <p className="t-body mt-4 text-ink-2">
            <span className="t-kicker mr-2 text-signal">What changed</span>
            {story.changeNote}
          </p>
        )}
        {story.whyItMatters && <WhyItMatters text={story.whyItMatters} className="mt-5" />}
        {deep && story.background && <p className="t-body mt-4 text-ink-2">{story.background}</p>}
        <StoryMeta story={story} ago={ago(story.lastReportAt, now, tz)} className="mt-5" />
      </div>
    </article>
  );
}

/** A numbered briefing item. The thumbnail sits beside the headline only, so the summary keeps a full, comfortable measure. */
export function StoryItem({ story, n, now, tz, deep, thumb }: { story: StoryCard; n: number; thumb?: boolean; deep?: boolean } & Ctx) {
  const showThumb = thumb && story.imageUrl;
  return (
    <article className="hover-lift group relative grid grid-cols-[2.1rem_1fr] gap-x-3 py-6 md:grid-cols-[2.6rem_1fr] md:gap-x-4">
      <span aria-hidden className="t-numeral pt-[0.2rem] text-[1.35rem] md:text-[1.6rem]">
        {String(n).padStart(2, "0")}
      </span>
      <div className="min-w-0">
        <div className={showThumb ? "flex items-start gap-4 md:gap-6" : ""}>
          <div className="min-w-0 flex-1">
            <Kicker category={story.category} topics={story.topics} developing={story.developing} canada={story.canadaRelevant} className="mb-2" />
            <h3 className="t-display-s">
              <Link href={storyHref(story)} className="hover-title transition-colors after:absolute after:inset-0 md:after:hidden">
                {story.headline}
              </Link>
            </h3>
          </div>
          {showThumb && (
            <Link href={storyHref(story)} tabIndex={-1} aria-hidden className="block w-[4.75rem] shrink-0 md:w-[8rem]">
              <Picture src={story.imageUrl} alt="" ratio="1 / 1" fallback={story.category} className="rounded-[10px] md:rounded-[6px]" sizes="140px" />
            </Link>
          )}
        </div>
        <p className={`t-body mt-2.5 text-ink-2 ${deep ? "" : "max-md:line-clamp-4"}`}>{story.summary}</p>
        {deep && story.whyItMatters && <WhyItMatters text={story.whyItMatters} className="mt-4" />}
        {deep && story.background && <p className="t-small mt-3 text-ink-2">{story.background}</p>}
        <StoryMeta story={story} ago={ago(story.lastReportAt, now, tz)} className="mt-3" />
      </div>
    </article>
  );
}

/** Feed tile: image above, used in the top grid of World and Tech. */
export function StoryTile({ story, now, tz, size = "m" }: { story: StoryCard; size?: "m" | "l" } & Ctx) {
  return (
    <article className="hover-lift group flex flex-col">
      <Link href={storyHref(story)} tabIndex={-1} aria-hidden className="block">
        <Picture src={story.imageUrl} alt="" ratio={size === "l" ? "16 / 10" : "3 / 2"} fallback={story.category} className="rounded-[4px]" sizes="(min-width: 1024px) 33vw, 100vw" />
      </Link>
      <Kicker topics={story.topics} developing={story.developing} canada={story.canadaRelevant} className="mt-4 mb-2" />
      <h3 className={size === "l" ? "t-display-m" : "t-display-s"}>
        <Link href={storyHref(story)} className="hover-title transition-colors">
          {story.headline}
        </Link>
      </h3>
      <p className="t-body mt-2 line-clamp-4 text-ink-2">{story.summary}</p>
      <StoryMeta story={story} ago={ago(story.lastReportAt, now, tz)} className="mt-3" />
    </article>
  );
}

/** Text-only row for the long tail of a feed. */
export function StoryRow({ story, now, tz }: { story: StoryCard } & Ctx) {
  return (
    <article className="group relative py-5">
      <Kicker topics={story.topics} developing={story.developing} canada={story.canadaRelevant} className="mb-1.5" />
      <h3 className="t-headline">
        <Link href={storyHref(story)} className="hover-title transition-colors after:absolute after:inset-0">
          {story.headline}
        </Link>
      </h3>
      <p className="t-small mt-1.5 line-clamp-2 text-ink-2">{story.summary}</p>
      <StoryMeta story={story} ago={ago(story.lastReportAt, now, tz)} className="mt-2" />
    </article>
  );
}

/** Headline-only line for "Also notable". */
export function StoryLine({ story, now, tz }: { story: StoryCard } & Ctx) {
  return (
    <li className="group relative border-b border-rule py-4">
      <Kicker category={story.category} topics={story.topics.slice(0, 1)} developing={story.developing} className="mb-1" />
      <Link href={storyHref(story)} className="t-headline hover-title block transition-colors after:absolute after:inset-0">
        {story.headline}
      </Link>
      <p className="t-meta mt-1">
        {story.sourceCount > 1 ? `${story.sourceCount} outlets · ` : ""}
        {ago(story.lastReportAt, now, tz)}
      </p>
    </li>
  );
}
