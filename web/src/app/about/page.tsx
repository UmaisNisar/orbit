import type { Metadata } from "next";
import Link from "next/link";
import { OrbitMark } from "@/components/icons";
import { MobileTopBar } from "@/components/shell/MobileTopBar";
import { api } from "@/lib/api";

export const metadata: Metadata = { title: "How ORBIT decides" };

type N = Record<string, number | Record<string, number>>;

export default async function AboutPage() {
  const res = await api.methodology();
  const e = res.ok ? (res.data.editorial as unknown as { news: N; movies: N; tv: N; briefing: N }) : null;
  const w = (e?.news.weights ?? {}) as Record<string, number>;
  const total = Object.entries(w).filter(([k]) => !["personalBoost", "canadaBoost"].includes(k)).reduce((a, [, v]) => a + v, 0) || 1;
  const pct = (k: string) => `${Math.round(((w[k] ?? 0) / total) * 100)}%`;
  const m = e?.movies as Record<string, number> | undefined;
  const t = e?.tv as Record<string, number> | undefined;
  const fmt = (n?: number) => (n == null ? "—" : n.toLocaleString("en-US"));

  return (
    <>
      <MobileTopBar title="How ORBIT decides" back="/settings" alwaysTitle />
      <article className="page pb-nav">
        <div className="mx-auto max-w-[44rem] pt-2 lg:pt-14">
          <OrbitMark size={40} className="text-accent" />
          <h1 className="t-display-xl mt-4">How ORBIT decides</h1>
          <p className="t-lede mt-4">
            Know what’s happening. Understand why it matters. Watch only what’s worth watching. ORBIT is a filter, and a filter is only
            trustworthy if you can see how it works. Here is all of it.
          </p>

          <H id="news">News: importance, not popularity</H>
          <P>
            ORBIT reads {res.ok ? res.data.sources.length : "dozens of"} established publishers’ public feeds through the day. Reports about the
            same event are grouped into one story, so one announcement never appears five times. Every story then has to clear an evidence floor:
            at least {fmt(e?.news.minSources as number)} independent outlets, or a single highly credible outlet whose report is judged high-impact.
          </P>
          <P>Stories that clear the floor are ranked on separate signals. Clicks and social shares are not among them.</P>
          <table className="mt-5 w-full text-left text-[0.95rem]">
            <caption className="sr-only">Ranking signals and their weights</caption>
            <thead className="t-kicker text-ink-3"><tr><th className="py-2 font-semibold">Signal</th><th className="py-2 font-semibold">What it measures</th><th className="py-2 text-right font-semibold">Weight</th></tr></thead>
            <tbody className="divide-y divide-rule border-y border-rule">
              {[
                ["Impact", "How many people, and how deeply, the development affects", "impact"],
                ["Corroboration", "How many independent outlets report it", "corroboration"],
                ["Reach", "Local, national, international or global consequence", "reach"],
                ["Urgency", "Whether it is unfolding now", "urgency"],
                ["Freshness", "How recent the latest reporting is", "freshness"],
                ["Credibility", "The reporting standards of the outlets involved", "credibility"],
                ["Novelty", "New story or genuine new development, versus continuing coverage", "novelty"],
              ].map(([name, what, key]) => (
                <tr key={key}><td className="py-2.5 pr-3 font-medium">{name}</td><td className="py-2.5 pr-3 text-ink-2">{what}</td><td className="t-mono py-2.5 text-right">{pct(key)}</td></tr>
              ))}
            </tbody>
          </table>
          <P>
            Shopping deals, product reviews, celebrity gossip, opinion columns and rumours are marked as noise and kept out. Your followed topics
            add a small boost; muted topics are removed, except the day’s three most important stories, which always stay.
          </P>

          <H id="ai">Where AI is used, and how it’s checked</H>
          <P>
            For the most important stories, an AI model (Google Gemini) drafts the neutral headline, summary, key facts, “why it matters” and
            open questions. It sees only the outlets’ own headlines and excerpts, never full articles, and it’s told to use nothing else. Then
            ORBIT checks its work: every key fact must cite the reports it came from, and any number that doesn’t appear in those reports gets the
            sentence removed. Claims are labelled as claims, with who made them. Analysis is labelled as analysis. Each story links to the
            original journalism.
          </P>

          <H id="screen">Film & TV: a strict bar</H>
          <P>
            ORBIT is comfortable showing a handful of titles, or none. Being new, heavily advertised or on a big streaming service doesn’t count.
            Each label means something different and measurable:
          </P>
          <dl className="mt-5 divide-y divide-rule border-y border-rule">
            {[
              ["Commercial hit", `At least ${m ? `$${Math.round((m.commercialHitGross ?? 0) / 1e6)} million` : "a high"} worldwide box office (Wikipedia). A hit isn’t proof of quality; mixed reviews are noted.`],
              ["Critically acclaimed", `Rotten Tomatoes ≥ ${m?.acclaimTomatometer ?? "—"}% or Metacritic ≥ ${m?.acclaimMetascore ?? "—"}, as recorded on Wikidata, with real audience interest.`],
              ["Cultural phenomenon", `About ${fmt(m?.sustainedInterestViews)}+ people a day reading about it on Wikipedia for a month, with articles in 40+ languages.`],
              ["Interest rising", `Daily readers up ${m ? Math.round(((m.risingRatio ?? 1) - 1) * 100) : "—"}%+ in a week, and only counted alongside good reviews. A brief spike alone isn’t relevance.`],
              ["Widely followed (TV)", `About ${fmt(t?.sustainedInterestViews)}+ daily Wikipedia readers over 30 days while the series is airing.`],
              ["Acclaimed season (TV)", `The current season’s episodes average ${t?.seasonRating ?? "—"}+ with TVmaze viewers. On its own, only for a newer scripted series that people are also talking about.`],
              ["Highly anticipated", `Not out yet, but ${fmt(m?.anticipatedViews)}+ people a day are already reading about it.`],
            ].map(([k, v]) => (
              <div key={k} className="grid gap-1 py-3 sm:grid-cols-[12rem_1fr] sm:gap-4">
                <dt className="font-medium">{k}</dt>
                <dd className="text-ink-2">{v}</dd>
              </div>
            ))}
          </dl>
          <P>
            ORBIT doesn’t publish a blended score: popularity, quality and timing stay separate, and every reason on a title shows the number
            behind it. Page views measure interest, not viewing; platforms don’t publish comparable viewership, so ORBIT doesn’t claim any.
          </P>

          <H id="culture">Internet culture: spread, not noise</H>
          <P>
            The Culture tab answers one question: what is everyone online talking about, and why? Candidates come only from documentation and
            reporting — Know Your Meme’s confirmed entries and explainers, and outlets that cover internet culture as a beat. A platform saying a
            word is popular never creates a trend on its own.
          </P>
          <P>
            ORBIT then looks for measured evidence of spread: Bluesky’s public trending topics, Mastodon’s trending hashtags (with a week of usage,
            so growth is measured rather than assumed) and Google’s trending searches.
            {res.ok && res.data.culture.notConfigured.length > 0 ? ` ${res.data.culture.notConfigured.join(", ")} is supported but not connected.` : ""}{" "}
            {res.ok ? res.data.culture.notAvailable.join(", ") : "TikTok, Instagram, X and YouTube"} don’t offer open trend data, so ORBIT can’t see them
            directly and never claims numbers from them.
          </P>
          <dl className="mt-5 divide-y divide-rule border-y border-rule">
            {[
              ["Evidence", "Two independent outlets, or one plus a measured platform signal. A Know Your Meme entry alone only counts for something broadly recognisable."],
              ["Spreading", "Measured growth on a platform, plus coverage beyond where it started."],
              ["Widespread", "Three or more outlets and trending on more than one platform."],
              ["Emerging", "First reported in the last four days, with early growth."],
              ["Fading", "No new reporting for four days and signals have cooled."],
              ["Resurfacing", "Reporting says an older meme is in wide use again. Anniversary posts don’t count."],
              ["Left out", "Harassment, doxxing, intimate images, dangerous challenges, anything exposing a private person or a child, and drama that matters only as drama."],
            ].map(([k, v]) => (
              <div key={k} className="grid gap-1 py-3 sm:grid-cols-[12rem_1fr] sm:gap-4">
                <dt className="font-medium">{k}</dt>
                <dd className="text-ink-2">{v}</dd>
              </div>
            ))}
          </dl>
          <P>
            Every trend gets a plain explanation: what it is, where it came from (marked documented, reported or unclear), what it means and how
            it’s used. The AI drafting it sees only the sources’ headlines and excerpts, and any date or number not in them is removed.
          </P>

          <H id="integrity">What ORBIT will never do</H>
          <ul className="mt-3 list-disc space-y-1.5 pl-5 text-ink-2 marker:text-ink-3">
            <li>Invent news, quotes, statistics, sources or links.</li>
            <li>Claim something is trending, popular or available to stream without data to show it.</li>
            <li>Present old reporting as breaking, or cached data as live (offline copies say when they’re from).</li>
            <li>Reproduce full articles. You get a summary and a link to the original.</li>
            <li>Lower the bar to fill the screen.</li>
          </ul>

          {res.ok && (
            <>
              <H id="sources">Publishers</H>
              <P>Tier 1: established newsrooms with corrections policies and original reporting. Tier 2: reputable national or specialist outlets. Tier 3: trade press, used for corroboration only.</P>
              <ul className="mt-4 grid gap-x-8 sm:grid-cols-2">
                {[...res.data.sources].sort((a, b) => a.tier - b.tier || a.name.localeCompare(b.name)).map((s) => (
                  <li key={s.id} className="flex items-baseline justify-between gap-3 border-b border-rule py-2 text-[0.92rem]">
                    <a href={s.homepage} target="_blank" rel="noopener noreferrer" className="link-quiet">{s.name}</a>
                    <span className="t-meta shrink-0">{s.region} · Tier {s.tier}</span>
                  </li>
                ))}
              </ul>
            </>
          )}

          <H id="credits">Data & credits</H>
          <P>
            News: each publisher’s public RSS feed, linked back on every story. Film & TV: Wikidata (CC0), Wikipedia (CC BY-SA) and Wikimedia page
            views; TVmaze (CC BY-SA) for schedules, artwork and episode ratings. Film posters shown from Wikipedia are non-free images used for
            identification. Where-to-watch data, when configured, comes from JustWatch via TMDB.
          </P>
          <p className="mt-10 text-center">
            <Link href="/" className="press inline-flex h-11 items-center rounded-full bg-surface px-5 font-medium">Back to today’s brief</Link>
          </p>
        </div>
      </article>
    </>
  );
}

function H({ id, children }: { id: string; children: React.ReactNode }) {
  return <h2 id={id} className="t-display-m mt-14 scroll-mt-24 border-t border-rule pt-6">{children}</h2>;
}

function P({ children }: { children: React.ReactNode }) {
  return <p className="t-body-serif mt-4 text-ink-2">{children}</p>;
}
