import Link from "next/link";
import { IconArrowRight, OrbitMark } from "@/components/icons";
import { RefreshButton } from "@/components/RefreshButton";
import { MobileTopBar } from "@/components/shell/MobileTopBar";
import { StoryItem, StoryLead, StoryLine } from "@/components/stories";
import { PosterCard } from "@/components/titles";
import { TrendRow } from "@/components/trends";
import { DataAsOf, EmptyState, ErrorState, Segmented, StatusNotices } from "@/components/ui";
import { api, readerPrefs } from "@/lib/api";
import { renderContext } from "@/lib/context";
import { dateLine, greeting, plural, timeOfDay } from "@/lib/format";
import type { Briefing } from "@/lib/types";

export default async function TodayPage({ searchParams }: PageProps<"/">) {
  const sp = await searchParams;
  const prefs = await readerPrefs();
  const depth = sp.depth === "deep" ? "deep" : sp.depth === "quick" ? "quick" : prefs.depth;
  const { now, tz } = await renderContext();
  const res = await api.briefing(prefs, depth);

  return (
    <>
      <MobileTopBar title="Today" />
      <div className="page pb-nav">
        {res.ok ? <Brief b={res.data} depth={depth} culture={prefs.culture} now={now} tz={tz} /> : <ErrorState message={res.message} retryHref="/" />}
      </div>
    </>
  );
}

function Brief({ b, depth, culture, now, tz }: { b: Briefing; depth: "quick" | "deep"; culture: boolean; now: number; tz: string }) {
  const ctx = { now, tz };
  const storyCount = (b.lead ? 1 : 0) + b.top.length;
  const updated = b.status.newsUpdatedAt;
  const deep = depth === "deep";

  return (
    <>
      <DataAsOf iso={updated ?? b.generatedAt} />

      {/* ── Masthead ───────────────────────────────────────────── */}
      <header className="pt-1 pb-6 lg:grid lg:grid-cols-12 lg:items-end lg:gap-10 lg:pt-12 lg:pb-10">
        <div className="lg:col-span-8">
          <p className="t-kicker text-ink-3">
            <span className="max-sm:hidden">{greeting(new Date(now), tz)} · </span>
            {dateLine(new Date(now), tz)}
          </p>
          <h1 className="t-display-xl mt-2">Your Daily Brief</h1>
          <p className="t-lede mt-2.5 max-w-[36rem] max-sm:text-[1.05rem]">
            {storyCount > 0
              ? `${plural(storyCount, "story", "stories")} that matter today${b.screen.length ? `, and ${b.screen.length === 1 ? "one thing" : `${b.screen.length} things`} worth watching` : ""}.`
              : "A quiet moment in the news cycle."}
          </p>
        </div>
        <div className="mt-5 flex flex-wrap items-center justify-between gap-3 lg:col-span-4 lg:mt-0 lg:flex-col lg:items-end">
          <div className="flex flex-wrap items-center gap-x-2.5 gap-y-1 text-[0.84rem] text-ink-2 lg:justify-end">
            <span>≈ {b.readingMinutes} min</span>
            {updated && (
              <>
                <span aria-hidden className="text-ink-3">·</span>
                <span>Updated {timeOfDay(updated, tz)}</span>
              </>
            )}
            <RefreshButton className="-ml-1 max-sm:hidden" />
          </div>
          <Segmented
            label="Briefing depth"
            value={depth}
            options={[
              { value: "quick", label: "Quick", href: "/?depth=quick" },
              { value: "deep", label: "In depth", href: "/?depth=deep" },
            ]}
          />
        </div>
      </header>

      {(b.status.stale || b.status.mode === "demo") && (
        <div className="mb-8">
          <StatusNotices status={b.status} only="stale" />
        </div>
      )}

      {!b.lead ? (
        <EmptyState title="Nothing has cleared ORBIT’s bar yet">
          <p>The newsroom is still gathering today’s reporting. Stories appear once they’re confirmed by independent outlets.</p>
        </EmptyState>
      ) : (
        <>
          {/* ── Lead ─────────────────────────────────────────────── */}
          <section aria-label="Lead story" className="lg:border-t lg:border-rule lg:pt-10">
            <StoryLead story={b.lead} deep={deep} {...ctx} />
          </section>

          {/* ── The briefing ─────────────────────────────────────── */}
          {b.top.length > 0 && (
            <section aria-labelledby="top-h" className="mt-12 lg:mt-16">
              <div className="flex items-end justify-between border-t-2 border-ink pt-3">
                <h2 id="top-h" className="t-display-s">The briefing</h2>
                <p className="t-meta">{deep ? "With context" : "The essentials"}</p>
              </div>
              <div className="lg:grid lg:grid-cols-2 lg:gap-x-12">
                {splitColumns(b.top).map((col, ci) => (
                  <div key={ci} className={`divide-y divide-rule ${ci === 1 ? "border-t border-rule lg:border-t-0" : ""}`}>
                    {col.map(({ s, n }) => (
                      <StoryItem key={s.id} story={s} n={n} deep={deep} thumb={n <= 4} {...ctx} />
                    ))}
                  </div>
                ))}
              </div>
            </section>
          )}
        </>
      )}

      {/* ── Screen ───────────────────────────────────────────────── */}
      {b.screen.length > 0 && (
        <section aria-labelledby="screen-h" className="screen-room -mx-[var(--gutter)] mt-14 px-[var(--gutter)] py-10 md:mt-16 md:rounded-[12px] md:mx-0 md:px-9 md:py-12">
          <div className="flex items-end justify-between gap-4">
            <div>
              <p className="t-kicker text-accent">Worth your screen time</p>
              <h2 id="screen-h" className="t-display-m mt-1.5">Only what clears the bar</h2>
            </div>
            <Link href="/movies" className="press hidden items-center gap-1.5 text-[0.9rem] text-ink-2 hover:text-ink md:inline-flex">
              Film & TV <IconArrowRight size={16} />
            </Link>
          </div>
          <div
            style={{ "--cols": Math.max(4, b.screen.length) } as React.CSSProperties}
            className="snap-row -mx-[var(--gutter)] mt-7 auto-cols-[44%] gap-4 sm:auto-cols-[30%] md:mx-0 md:grid-flow-row md:grid-cols-4 md:gap-6 md:overflow-visible md:px-0 lg:[grid-template-columns:repeat(var(--cols),minmax(0,1fr))]"
          >
            {b.screen.map((t, i) => (
              <PosterCard key={t.id} title={t} priority={i < 2} />
            ))}
          </div>
          <div className="mt-7 flex gap-5 text-[0.9rem] md:hidden">
            <Link href="/movies" className="press inline-flex items-center gap-1.5 text-ink-2">Film <IconArrowRight size={16} /></Link>
            <Link href="/tv" className="press inline-flex items-center gap-1.5 text-ink-2">TV <IconArrowRight size={16} /></Link>
          </div>
        </section>
      )}

      {/* ── Internet culture: the lighter counterpoint ───────────── */}
      {culture && (
        <section aria-labelledby="culture-h" className="mt-14 lg:mt-16">
          <div className="flex items-end justify-between border-t-2 border-culture pt-3">
            <div>
              <p className="t-kicker text-culture">Internet culture</p>
              <h2 id="culture-h" className="t-display-s mt-1">
                Online right now
              </h2>
            </div>
            <Link href="/culture" className="press inline-flex items-center gap-1.5 text-[0.9rem] text-ink-2 hover:text-ink">
              All trends <IconArrowRight size={16} />
            </Link>
          </div>
          {b.culture.length > 0 ? (
            <div className="mt-6 grid gap-6 md:grid-cols-3 md:gap-7">
              {b.culture.map((t) => <TrendRow key={t.id} trend={t} {...ctx} />)}
            </div>
          ) : (
            // The brief leaves out sensitive trends, so on a thin week this can be empty while the Culture page isn't.
            <p className="t-small mt-4 max-w-[38rem] text-ink-2">
              No meme or viral moment has clearly spread beyond one corner of the internet today.{" "}
              <Link href="/culture" className="link-quiet text-ink">See what ORBIT is tracking</Link>
            </p>
          )}
        </section>
      )}

      {/* ── Also notable ─────────────────────────────────────────── */}
      {b.alsoNotable.length > 0 && (
        <section aria-labelledby="also-h" className="mt-14 lg:mt-16">
          <div className="flex items-end justify-between border-t-2 border-ink pt-3">
            <h2 id="also-h" className="t-display-s">Also notable</h2>
          </div>
          <ul className="grid md:grid-cols-2 md:gap-x-12 lg:grid-cols-4">
            {b.alsoNotable.map((s) => (
              <StoryLine key={s.id} story={s} {...ctx} />
            ))}
          </ul>
        </section>
      )}

      {/* ── A natural end ────────────────────────────────────────── */}
      <footer className="mt-16 mb-6 flex flex-col items-center border-t border-rule pt-12 pb-6 text-center lg:mt-20">
        <OrbitMark size={34} className="text-ink-3" />
        <p className="t-display-s mt-4">You’re up to date.</p>
        <p className="t-small mt-2 max-w-sm text-ink-2">
          That’s everything that cleared ORBIT’s bar{updated ? ` as of ${timeOfDay(updated, tz)}` : ""}. The brief refreshes through the day; there’s no need to keep checking.
        </p>
        <RefreshButton className="mt-4 sm:hidden" />
        <div className="mt-6 flex gap-2">
          <Link href="/world" className="press inline-flex h-10 items-center gap-1.5 rounded-full bg-surface px-4 text-[0.9rem] font-medium">More World</Link>
          <Link href="/tech" className="press inline-flex h-10 items-center gap-1.5 rounded-full bg-surface px-4 text-[0.9rem] font-medium">More Tech</Link>
        </div>
      </footer>
    </>
  );
}

/** Two newspaper columns that read top-to-bottom, numbered continuously after the lead. */
function splitColumns<T>(items: T[]) {
  const numbered = items.map((s, i) => ({ s, n: i + 2 }));
  const half = Math.ceil(numbered.length / 2);
  return [numbered.slice(0, half), numbered.slice(half)];
}
