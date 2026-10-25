import Link from "next/link";
import { MobileTopBar } from "@/components/shell/MobileTopBar";
import { StoryLead, StoryRow, StoryTile } from "@/components/stories";
import { DataAsOf, EmptyState, ErrorState, StatusNotices } from "@/components/ui";
import { api, readerPrefs } from "@/lib/api";
import { renderContext } from "@/lib/context";
import { timeOfDay } from "@/lib/format";
import type { Category, StoryCard } from "@/lib/types";

const COPY: Record<Category, { title: string; lede: string }> = {
  world: {
    title: "World",
    lede: "The developments shaping countries, economies and lives — ranked by consequence and corroboration, not clicks.",
  },
  tech: {
    title: "Tech",
    lede: "Technology that changes how people live and work. Not every launch, rumour or funding round.",
  },
};

export async function SectionFeed({ category, searchParams }: { category: Category; searchParams: Record<string, string | string[] | undefined> }) {
  const topic = typeof searchParams.topic === "string" ? searchParams.topic : undefined;
  const page = Math.max(1, Number(searchParams.page) || 1);
  const prefs = await readerPrefs();
  const { now, tz } = await renderContext();
  const res = await api.stories(category, prefs, topic, page);
  const copy = COPY[category];
  const base = `/${category}`;

  return (
    <>
      <MobileTopBar title={copy.title} />
      <div className={`page pb-nav ${category === "tech" ? "section-tech" : "section-world"}`}>
        <header className="relative pt-2 pb-6 lg:pt-12 lg:pb-8">
          <div aria-hidden className={`motif ${category === "tech" ? "motif-tech" : "motif-world"}`} />
          <p className={`t-kicker ${category === "tech" ? "t-mono text-tech" : "text-world"}`}>{category === "tech" ? "// section" : "Section"}</p>
          <h1 className="t-display-xl mt-2">{copy.title}</h1>
          <p className="t-lede mt-3 max-w-[38rem]">{copy.lede}</p>
          {res.ok && (
            <p className="t-meta mt-4">
              {res.data.total} {res.data.total === 1 ? "story" : "stories"} cleared the bar in the last two and a half days
              {res.data.status.newsUpdatedAt ? ` · Updated ${timeOfDay(res.data.status.newsUpdatedAt, tz)}` : ""}
            </p>
          )}
        </header>

        {res.ok && res.data.topics.length > 0 && (
          <nav aria-label={`${copy.title} topics`} className="sticky top-[calc(env(safe-area-inset-top)+var(--topbar-h))] z-30 -mx-[var(--gutter)] mb-4 bg-bg/95 backdrop-blur-md lg:top-[var(--masthead-h)]">
            <ul className="no-scrollbar flex gap-2 overflow-x-auto border-b border-rule px-[var(--gutter)] py-3">
              <TopicChip href={base} active={!topic} label="All" category={category} />
              {res.data.topics.map((t) => (
                <TopicChip key={t.key} href={`${base}?topic=${t.key}`} active={topic === t.key} label={t.label} category={category} />
              ))}
            </ul>
          </nav>
        )}

        {!res.ok ? (
          <ErrorState message={res.message} retryHref={base} />
        ) : res.data.stories.length === 0 ? (
          <EmptyState
            title={topic ? "Nothing in this topic has cleared the bar" : "Nothing has cleared the bar yet"}
            action={topic ? <Link href={base} className="press inline-flex h-11 items-center rounded-full bg-surface px-5 font-medium">See all {copy.title}</Link> : undefined}
          >
            <p>ORBIT only shows stories confirmed by independent outlets or judged consequential. Quiet is a valid answer.</p>
          </EmptyState>
        ) : (
          <>
            <DataAsOf iso={res.data.status.newsUpdatedAt} />
            <div className="mb-6"><StatusNotices status={res.data.status} only="stale" /></div>
            <Feed stories={res.data.stories} now={now} tz={tz} first={page === 1} />
            {res.data.total > page * res.data.pageSize && (
              <div className="mt-10 flex justify-center">
                <Link
                  href={`${base}?${new URLSearchParams({ ...(topic ? { topic } : {}), page: String(page + 1) })}`}
                  className="press inline-flex h-11 items-center rounded-full bg-surface px-6 font-medium"
                >
                  Show more stories
                </Link>
              </div>
            )}
            {page > 1 && (
              <div className="mt-6 flex justify-center">
                <Link href={topic ? `${base}?topic=${topic}` : base} className="t-meta link-quiet">Back to the top stories</Link>
              </div>
            )}
          </>
        )}
      </div>
    </>
  );
}

function TopicChip({ href, active, label, category }: { href: string; active: boolean; label: string; category: Category }) {
  return (
    <li className="shrink-0">
      <Link
        href={href}
        scroll={false}
        aria-current={active ? "true" : undefined}
        className={`press inline-flex h-9 items-center rounded-full px-4 text-[0.86rem] font-medium transition-colors ${
          active ? (category === "tech" ? "bg-tech text-bg" : "bg-world text-bg") : "bg-surface text-ink-2 hover:text-ink"
        }`}
      >
        {label}
      </Link>
    </li>
  );
}

function Feed({ stories, now, tz, first }: { stories: StoryCard[]; now: number; tz: string; first: boolean }) {
  const ctx = { now, tz };
  if (!first) {
    return (
      <div className="grid divide-y divide-rule md:grid-cols-2 md:gap-x-12 md:divide-y-0">
        {stories.map((s) => <div key={s.id} className="md:border-b md:border-rule"><StoryRow story={s} {...ctx} /></div>)}
      </div>
    );
  }
  const dayAgo = now - 24 * 3600_000;
  const [lead, ...rest] = stories;
  const tiles = rest.slice(0, 6);
  const remaining = rest.slice(6);
  const recent = remaining.filter((s) => new Date(s.lastReportAt).getTime() >= dayAgo);
  const earlier = remaining.filter((s) => new Date(s.lastReportAt).getTime() < dayAgo);

  return (
    <>
      <section aria-label="Top story" className="pt-2 lg:pt-6">
        <StoryLead story={lead} {...ctx} />
      </section>

      {tiles.length > 0 && (
        <section aria-label="Top stories" className="mt-12 grid gap-x-8 gap-y-11 border-t border-rule pt-10 sm:grid-cols-2 lg:grid-cols-3">
          {tiles.map((s) => <StoryTile key={s.id} story={s} {...ctx} />)}
        </section>
      )}

      {recent.length > 0 && (
        <section aria-labelledby="more-h" className="mt-14">
          <h2 id="more-h" className="t-kicker border-t-2 border-ink pt-3 text-ink">More stories</h2>
          <div className="grid divide-y divide-rule md:grid-cols-2 md:gap-x-12 md:divide-y-0">
            {recent.map((s) => <div key={s.id} className="md:border-b md:border-rule"><StoryRow story={s} {...ctx} /></div>)}
          </div>
        </section>
      )}

      {earlier.length > 0 && (
        <section aria-labelledby="earlier-h" className="mt-14">
          <h2 id="earlier-h" className="t-kicker border-t-2 border-ink pt-3 text-ink">Earlier this week</h2>
          <p className="t-meta mt-1">Still relevant, but no new reporting in the last day.</p>
          <div className="grid divide-y divide-rule md:grid-cols-2 md:gap-x-12 md:divide-y-0">
            {earlier.map((s) => <div key={s.id} className="md:border-b md:border-rule"><StoryRow story={s} {...ctx} /></div>)}
          </div>
        </section>
      )}
    </>
  );
}
