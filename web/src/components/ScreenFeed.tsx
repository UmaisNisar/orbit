import Link from "next/link";
import { MobileTopBar } from "@/components/shell/MobileTopBar";
import { PosterCard, TitleFeature } from "@/components/titles";
import { DataAsOf, EmptyState, ErrorState } from "@/components/ui";
import { api } from "@/lib/api";
import { shortDate } from "@/lib/format";
import type { TitleCard, TitleKind } from "@/lib/types";

const COPY: Record<TitleKind, { title: string; kicker: string; lede: string; noun: string; empty: string }> = {
  movie: {
    title: "Film",
    kicker: "In release now",
    lede: "Only films that have earned the attention — a genuine hit, real acclaim or a true phenomenon. When nothing clears the bar, this page says so.",
    noun: "films",
    empty: "No film in release clears ORBIT’s bar right now. That happens between big releases, and it’s better than padding the list.",
  },
  tv: {
    title: "TV",
    kicker: "Airing now",
    lede: "Series people are actually watching and talking about this month — judged on the current season, not past glory.",
    noun: "series",
    empty: "No series on air clears ORBIT’s bar right now. Check back when the next big season lands.",
  },
};

const FILTERS: Record<TitleKind, { key: string; label: string }[]> = {
  movie: [
    { key: "commercialHit", label: "Hits" },
    { key: "criticallyAcclaimed", label: "Acclaimed" },
    { key: "culturalPhenomenon", label: "Phenomena" },
    { key: "audienceFavourite", label: "Audience favourites" },
  ],
  tv: [
    { key: "widelyFollowed", label: "Widely followed" },
    { key: "majorNewSeason", label: "New seasons" },
    { key: "acclaimedSeason", label: "Acclaimed seasons" },
    { key: "risingInterest", label: "Rising" },
  ],
};

export async function ScreenFeed({ kind, label }: { kind: TitleKind; label?: string }) {
  const res = await api.titles(kind);
  const copy = COPY[kind];
  const base = kind === "movie" ? "/movies" : "/tv";

  return (
    <div className="screen-room min-h-dvh">
      <MobileTopBar title={copy.title} />
      <div className="page pb-nav">
        <header className="pt-2 pb-7 lg:pt-12 lg:pb-9">
          <p className="t-kicker text-accent">{copy.kicker}</p>
          <h1 className="t-display-xl mt-2">{copy.title}</h1>
          <p className="t-lede mt-3 max-w-[38rem]">{copy.lede}</p>
          {res.ok && (
            <p className="t-meta mt-4">
              {res.data.titles.length} of {res.data.candidatesConsidered} {copy.noun} measured clear the bar
              {res.data.status.entertainmentUpdatedAt ? ` · Checked ${shortDate(res.data.status.entertainmentUpdatedAt)}` : ""}
            </p>
          )}
        </header>

        {!res.ok ? (
          <ErrorState message={res.message} retryHref={base} />
        ) : (
          <Body titles={res.data.titles} upcoming={res.data.upcoming} kind={kind} base={base} label={label} empty={copy.empty} />
        )}

        <footer className="mt-16 border-t border-rule pt-6">
          <p className="t-meta max-w-3xl leading-relaxed">
            Signals come from Wikipedia and Wikidata (box office, recorded Rotten Tomatoes and Metacritic scores, public page-view counts){kind === "tv" ? ", and TVmaze (schedules, artwork and viewer episode ratings)" : ""}. ORBIT doesn’t invent popularity figures or publish a blended score; each reason shows the measurement behind it.{" "}
            <Link href="/about#screen" className="link-quiet text-ink-2">How titles qualify</Link>
          </p>
          {res.ok && <DataAsOf iso={res.data.status.entertainmentUpdatedAt} />}
        </footer>
      </div>
    </div>
  );
}

function Body({ titles, upcoming, kind, base, label, empty }: { titles: TitleCard[]; upcoming: TitleCard[]; kind: TitleKind; base: string; label?: string; empty: string }) {
  if (titles.length === 0 && upcoming.length === 0) return <EmptyState title="Nothing clears the bar right now"><p>{empty}</p></EmptyState>;
  const filters = FILTERS[kind].filter((f) => titles.some((t) => t.labels.some((l) => l.key === f.key)));
  const shown = label ? titles.filter((t) => t.labels.some((l) => l.key === label)) : titles;
  const [feature, ...rest] = label ? [undefined, ...shown] : shown;

  return (
    <>
      {filters.length > 1 && (
        <nav aria-label="Filter by reason" className="-mx-[var(--gutter)] mb-8">
          <ul className="no-scrollbar flex gap-2 overflow-x-auto px-[var(--gutter)]">
            {[{ key: "", label: "All" }, ...filters].map((f) => {
              const on = (label ?? "") === f.key;
              return (
                <li key={f.key || "all"} className="shrink-0">
                  <Link
                    href={f.key ? `${base}?label=${f.key}` : base}
                    scroll={false}
                    aria-current={on ? "true" : undefined}
                    className={`press inline-flex h-9 items-center rounded-full px-4 text-[0.86rem] font-medium transition-colors ${on ? "bg-accent text-accent-ink" : "bg-surface text-ink-2 hover:text-ink"}`}
                  >
                    {f.label}
                  </Link>
                </li>
              );
            })}
          </ul>
        </nav>
      )}

      {feature && (
        <section aria-label="Featured" className="-mx-[var(--gutter)] md:mx-0">
          <TitleFeature title={feature} />
        </section>
      )}

      {rest.length > 0 && (
        <section aria-label={label ? "Filtered titles" : "More that clear the bar"} className="mt-10 grid grid-cols-2 gap-x-4 gap-y-10 sm:grid-cols-3 md:gap-x-6 lg:grid-cols-5">
          {rest.map((t, i) => t && <PosterCard key={t.id} title={t} priority={i < 4} />)}
        </section>
      )}

      {upcoming.length > 0 && !label && (
        <section aria-labelledby="soon-h" className="mt-16">
          <div className="border-t-2 border-accent pt-3">
            <h2 id="soon-h" className="t-display-s">Coming soon</h2>
            <p className="t-meta mt-1">Not out yet, but unusually anticipated: these have a large audience reading about them before release.</p>
          </div>
          <div className="mt-6 grid grid-cols-2 gap-x-4 gap-y-8 sm:grid-cols-3 md:gap-x-6 lg:grid-cols-6">
            {upcoming.map((t) => <PosterCard key={t.id} title={t} compact />)}
          </div>
        </section>
      )}
    </>
  );
}
