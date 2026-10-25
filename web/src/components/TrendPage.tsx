import Link from "next/link";
import { SaveButton, ShareButton } from "@/components/actions";
import { IconExternal } from "@/components/icons";
import { Picture } from "@/components/media";
import { MissingTrend } from "@/components/MissingTrend";
import { MobileTopBar } from "@/components/shell/MobileTopBar";
import { Sparkline } from "@/components/Sparkline";
import { EvidenceLine, kindLabel, platformName, SignalRow, StatusChip, statusHint, trendHref, TrendRow } from "@/components/trends";
import { DataAsOf, ErrorState } from "@/components/ui";
import { api } from "@/lib/api";
import { renderContext } from "@/lib/context";
import { shortDate } from "@/lib/format";

const CERTAINTY = {
  documented: { label: "Documented origin", tone: "text-ok" },
  attributed: { label: "Reported origin, not confirmed", tone: "text-warn" },
  unclear: { label: "Origin unclear", tone: "text-ink-3" },
} as const;

export async function TrendPage({ id }: { id: string }) {
  const [res, { now, tz }] = await Promise.all([api.trend(id), renderContext()]);

  if (!res.ok) {
    return (
      <>
        <MobileTopBar title="Culture" back="/culture" alwaysTitle />
        <div className="page pb-nav">{res.status === 404 ? <MissingTrend id={id} /> : <ErrorState message={res.message} retryHref={`/culture/${id}`} />}</div>
      </>
    );
  }

  const d = res.data;
  const t = d.trend;
  const mastodon = t.signals.find((s) => s.platform === "mastodon" && s.series && s.series.length > 1);

  return (
    <>
      <DataAsOf iso={d.explainedAt ?? t.lastReportAt} />
      <MobileTopBar
        title="Culture"
        back="/culture"
        alwaysTitle
        actions={
          <>
            <ShareButton title={t.name} path={trendHref(t)} variant="icon" />
            <SaveButton trend={t} variant="icon" />
          </>
        }
      />
      <article className="page pb-nav">
        <div className="lg:grid lg:grid-cols-12 lg:gap-12 lg:pt-10">
          <div className="lg:col-span-8">
            <header className="max-w-[44rem] pt-2">
              <div className="flex flex-wrap items-center gap-2">
                <span className="t-kicker text-culture">{kindLabel(t.kind)}</span>
                <StatusChip status={t.status} size="m" />
              </div>
              <h1 className="t-trend mt-3 text-[clamp(2.1rem,1.5rem+2.4vw,3.4rem)] leading-[1.04]">{t.name}</h1>
              <EvidenceLine trend={t} now={now} tz={tz} className="mt-4" />
            </header>

            {t.imageUrl && (
              <figure className="mt-6 max-w-[48rem]">
                <Picture src={t.imageUrl} alt={`${t.name}`} ratio="4 / 3" priority fallback="culture" className="rounded-[18px]" sizes="(min-width: 1024px) 760px, 100vw" />
                {t.imageCredit && <figcaption className="t-meta mt-2">Image: {t.imageCredit}. Shown with a link to the source.</figcaption>}
              </figure>
            )}

            <div className="mt-8 max-w-[44rem]">
              {(d.safetyNote || t.sensitive) && (
                <p role="note" className="mb-8 rounded-[12px] bg-surface px-4 py-3 text-[0.94rem] text-ink-2">
                  <span className="t-kicker mr-2 text-ink-3">Context</span>
                  {d.safetyNote ?? "This involves real people and contested claims. ORBIT summarises the reporting without taking sides."}
                </p>
              )}

              <Section label="What it is">
                <p className="t-body-serif text-[1.22rem] leading-[1.55]">{d.whatItIs}</p>
              </Section>

              {d.origin && (
                <Section label="Where it came from">
                  <p className={`t-kicker mb-1.5 ${CERTAINTY[d.origin.certainty].tone}`}>{CERTAINTY[d.origin.certainty].label}</p>
                  <p className="t-body-serif">{d.origin.text}</p>
                  {d.origin.url && (
                    <a href={d.origin.url} target="_blank" rel="noopener noreferrer" className="t-small mt-2 inline-flex items-center gap-1.5 text-accent">
                      According to {d.origin.sourceName} <IconExternal size={14} />
                    </a>
                  )}
                </Section>
              )}

              {d.meaning && <Section label="What it means"><p className="t-body-serif">{d.meaning}</p></Section>}
              {d.howUsed && <Section label="How people use it"><p className="t-body-serif">{d.howUsed}</p></Section>}
              {d.whyNow && <Section label="Why it’s around now"><p className="t-body-serif">{d.whyNow}</p></Section>}

              <section aria-labelledby="sources-h" className="mt-12">
                <h2 id="sources-h" className="t-kicker border-t-2 border-ink pt-3">Sources</h2>
                <p className="t-meta mt-1">Original reporting and documentation. ORBIT links to posts rather than copying them.</p>
                <ol className="mt-2 divide-y divide-rule">
                  {d.reports.map((r) => (
                    <li key={r.url}>
                      <a href={r.url} target="_blank" rel="noopener noreferrer" className="group grid grid-cols-[1fr_auto] gap-x-4 py-4">
                        <span>
                          <span className="t-small font-semibold">{r.sourceName}</span>
                          <span className="t-meta"> · {shortDate(r.publishedAt, tz)}</span>
                          <span className="t-headline mt-1 block font-display group-hover:text-accent">{r.title}</span>
                          {r.excerpt && <span className="t-small mt-1 line-clamp-2 block text-ink-2">{r.excerpt}</span>}
                        </span>
                        <IconExternal size={18} className="mt-1 text-ink-3 group-hover:text-accent" />
                      </a>
                    </li>
                  ))}
                </ol>
              </section>
            </div>
          </div>

          <aside className="mt-10 space-y-6 lg:col-span-4 lg:mt-0">
            <div className="sticky top-[calc(var(--masthead-h)+1.5rem)] space-y-6">
              <div className="hidden gap-2 lg:flex">
                <SaveButton trend={t} />
                <ShareButton title={t.name} path={trendHref(t)} />
              </div>

              <section aria-labelledby="spread-h" className="rounded-[16px] bg-surface p-5">
                <h2 id="spread-h" className="t-kicker text-ink-3">Why it’s here</h2>
                {t.status && <p className="t-small mt-2 text-ink-2">{statusHint(t.status)}.</p>}
                {t.signals.length > 0 ? (
                  <div className="mt-2 divide-y divide-rule">{t.signals.map((s) => <SignalRow key={s.platform} s={s} />)}</div>
                ) : (
                  <p className="t-small mt-2 text-ink-2">
                    No matching trend on {["Bluesky", "Mastodon", "Google searches"].join(", ")} right now. It’s here on the strength of its coverage
                    {t.documentedByKym ? " and Know Your Meme documentation" : ""}.
                  </p>
                )}
                {mastodon && (
                  <div className="mt-4">
                    <Sparkline values={mastodon.series!} endDate={new Date(now).toISOString().slice(0, 10)} label={`Mastodon accounts using the tag, last ${mastodon.series!.length} days`} />
                  </div>
                )}
                <ul className="mt-4 space-y-1.5">
                  {d.reasons.filter((r) => !t.signals.some((s) => r.includes(s.detail))).map((r) => (
                    <li key={r} className="t-small flex gap-2 text-ink-2"><span aria-hidden className="mt-[0.55em] size-1 shrink-0 rounded-full bg-ink-3" />{r}</li>
                  ))}
                </ul>
                <p className="t-meta mt-4 leading-relaxed">
                  The explanation was drafted by AI from the sources’ headlines and excerpts only, then checked: any date or figure not in those sources was removed.{" "}
                  Platforms checked: {[...new Set(["Bluesky", "Mastodon", "Google", ...t.signals.map((s) => platformName(s.platform))])].join(", ")}.{" "}
                  <Link href="/about#culture" className="link-quiet text-ink-2">How trends qualify</Link>
                </p>
              </section>
            </div>
          </aside>
        </div>

        {d.related.length > 0 && (
          <section aria-labelledby="related-h" className="mt-16">
            <h2 id="related-h" className="t-display-s border-t-2 border-ink pt-3">Also online right now</h2>
            <div className="mt-6 grid gap-8 md:grid-cols-3">
              {d.related.map((r) => <TrendRow key={r.id} trend={r} now={now} tz={tz} />)}
            </div>
          </section>
        )}
      </article>
    </>
  );
}

function Section({ label, children }: { label: string; children: React.ReactNode }) {
  return (
    <section className="mt-9 first:mt-0">
      <h2 className="t-kicker mb-2.5 text-culture">{label}</h2>
      {children}
    </section>
  );
}
