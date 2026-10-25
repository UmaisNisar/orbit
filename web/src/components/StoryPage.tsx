import Link from "next/link";
import { redirect } from "next/navigation";
import { SaveButton, ShareButton } from "@/components/actions";
import { IconExternal } from "@/components/icons";
import { Picture } from "@/components/media";
import { MissingStory } from "@/components/MissingStory";
import { MobileTopBar } from "@/components/shell/MobileTopBar";
import { StoryRow, storyHref } from "@/components/stories";
import { CATEGORY_LABEL, DataAsOf, ErrorState, Kicker } from "@/components/ui";
import { api } from "@/lib/api";
import { renderContext } from "@/lib/context";
import { ago, plural, shortDate, timeOfDay } from "@/lib/format";
import type { Category, SourceRef, StoryDetail } from "@/lib/types";

export async function StoryPage({ category, id }: { category: Category; id: string }) {
  const res = await api.story(id);
  const { now, tz } = await renderContext();

  if (!res.ok) {
    return (
      <>
        <MobileTopBar title={CATEGORY_LABEL[category]} back={`/${category}`} alwaysTitle />
        <div className="page pb-nav">
          {res.status === 404 ? <MissingStory id={id} category={category} /> : <ErrorState message={res.message} retryHref={`/${category}/${id}`} />}
        </div>
      </>
    );
  }

  const d = res.data;
  const s = d.story;
  if (s.category !== category) redirect(storyHref(s));
  const ctx = { now, tz };
  const time = (iso: string) => {
    const sameDay = now - new Date(iso).getTime() < 20 * 3600_000;
    return sameDay ? timeOfDay(iso, tz) : `${shortDate(iso, tz)}, ${timeOfDay(iso, tz)}`;
  };

  return (
    <>
      <DataAsOf iso={d.synthesizedAt ?? s.lastReportAt} />
      <MobileTopBar
        title={CATEGORY_LABEL[category]}
        back={`/${category}`}
        alwaysTitle
        actions={
          <>
            <ShareButton title={s.headline} path={storyHref(s)} variant="icon" />
            <SaveButton story={s} variant="icon" />
          </>
        }
      />
      <article className="page pb-nav">
        <div className="lg:grid lg:grid-cols-12 lg:gap-12 lg:pt-10">
          <div className="lg:col-span-8">
            {/* ── Headline block ── */}
            <header className="max-w-[44rem] pt-2">
              <Kicker category={s.category} topics={s.topics} developing={s.developing} canada={s.canadaRelevant} />
              <h1 className="t-display-l mt-3">{s.headline}</h1>
              <p className="t-meta mt-4 flex flex-wrap gap-x-2 gap-y-1">
                <span>Reported by {plural(s.sourceCount, "outlet")}</span>
                <span aria-hidden>·</span>
                <span>First reported {time(s.firstSeenAt)}</span>
                {s.lastReportAt !== s.firstSeenAt && (
                  <>
                    <span aria-hidden>·</span>
                    <span>Latest report {ago(s.lastReportAt, now, tz).toLowerCase()}</span>
                  </>
                )}
              </p>
            </header>

            {s.imageUrl && (
              <figure className="-mx-[var(--gutter)] mt-6 md:mx-0">
                <Picture src={s.imageUrl} alt="" ratio="16 / 9" priority fallback={s.category} className="md:rounded-[4px]" sizes="(min-width: 1024px) 760px, 100vw" />
                {s.imageCredit && <figcaption className="t-meta mt-2 px-[var(--gutter)] md:px-0">Image: {s.imageCredit}</figcaption>}
              </figure>
            )}

            <div className="mt-7 max-w-[44rem]">
              <p className="t-body-serif text-[1.22rem] leading-[1.55]">{s.summary}</p>

              {d.whatChanged && (
                <Block label="What changed" tone="signal">
                  <p className="t-body-serif">{d.whatChanged}</p>
                </Block>
              )}

              {d.keyFacts.length > 0 && (
                <Block label="Key facts">
                  <ul className="space-y-4">
                    {d.keyFacts.map((f, i) => (
                      <li key={i} className="grid grid-cols-[auto_1fr] gap-x-3">
                        <span aria-hidden className={`mt-[0.62em] size-1.5 rounded-full ${f.kind === "claim" ? "border border-ink-3" : "bg-ink"}`} />
                        <div>
                          <p className="t-body-serif">{f.text}</p>
                          <p className="t-meta mt-1">
                            {f.kind === "claim" ? <span className="mr-1.5 rounded bg-warn-soft px-1.5 py-px text-[0.68rem] font-semibold tracking-wide text-warn uppercase">Claim</span> : null}
                            {sourceNames(f.sources)}
                          </p>
                        </div>
                      </li>
                    ))}
                  </ul>
                  <p className="t-meta mt-4">● reported as fact by the outlets named · ○ a claim attributed to a party, not independently established</p>
                </Block>
              )}

              {s.whyItMatters && (
                <Block label="Why it matters" tone="accent">
                  <p className="t-body-serif">{s.whyItMatters}</p>
                </Block>
              )}

              {s.background && (
                <Block label="Background">
                  <p className="t-body-serif text-ink-2">{s.background}</p>
                </Block>
              )}

              {d.implications && (
                <Block label="What it could mean" note="Analysis — an informed reading, not a fact">
                  <p className="t-body-serif text-ink-2">{d.implications}</p>
                </Block>
              )}

              {d.uncertain.length > 0 && (
                <Block label="Still unclear">
                  <ul className="list-disc space-y-2 pl-5 marker:text-ink-3">
                    {d.uncertain.map((u, i) => <li key={i} className="t-body-serif text-ink-2">{u}</li>)}
                  </ul>
                </Block>
              )}

              {d.watchNext.length > 0 && (
                <Block label="What to watch">
                  <ul className="list-disc space-y-2 pl-5 marker:text-ink-3">
                    {d.watchNext.map((u, i) => <li key={i} className="t-body-serif text-ink-2">{u}</li>)}
                  </ul>
                </Block>
              )}

              {d.perspectives.length > 0 && (
                <Block label="How outlets differ">
                  <ul className="space-y-3">
                    {d.perspectives.map((p) => (
                      <li key={p.source.id}>
                        <p className="t-small font-semibold">{p.source.name}</p>
                        <p className="t-body text-ink-2">{p.angle}</p>
                      </li>
                    ))}
                  </ul>
                </Block>
              )}

              {/* ── Original reporting ── */}
              <section aria-labelledby="sources-h" className="mt-12">
                <h2 id="sources-h" className="t-kicker border-t-2 border-ink pt-3">Original reporting</h2>
                <p className="t-meta mt-1">Read the full stories at their source. Most credible outlets first.</p>
                <ol className="mt-2 divide-y divide-rule">
                  {d.reports.map((r) => (
                    <li key={r.url}>
                      <a href={r.url} target="_blank" rel="noopener noreferrer" className="group grid grid-cols-[1fr_auto] gap-x-4 py-4">
                        <span>
                          <span className="t-small font-semibold">{r.sourceName}</span>
                          <span className="t-meta"> · {r.region} · {time(r.publishedAt)}{r.updatedAt ? ` (updated ${time(r.updatedAt)})` : ""}</span>
                          <span className="t-headline mt-1 block font-display group-hover:text-accent">{r.title}</span>
                          {r.excerpt && <span className="t-small mt-1 line-clamp-2 block text-ink-2">{r.excerpt}</span>}
                        </span>
                        <IconExternal size={18} className="mt-1 text-ink-3 group-hover:text-accent" />
                      </a>
                    </li>
                  ))}
                </ol>
              </section>

              {/* Phone: assessment and actions follow the reporting. */}
              <div className="mt-10 lg:hidden">
                <Assessment d={d} />
              </div>
            </div>
          </div>

          {/* ── Desktop rail ── */}
          <aside className="hidden lg:col-span-4 lg:block">
            <div className="sticky top-[calc(var(--masthead-h)+1.5rem)] space-y-8">
              <div className="flex gap-2">
                <SaveButton story={s} />
                <ShareButton title={s.headline} path={storyHref(s)} />
              </div>
              <Assessment d={d} />
            </div>
          </aside>
        </div>

        {d.related.length > 0 && (
          <section aria-labelledby="related-h" className="mt-16">
            <h2 id="related-h" className="t-display-s border-t-2 border-ink pt-3">Related</h2>
            <div className="grid divide-y divide-rule md:grid-cols-2 md:gap-x-12 md:divide-y-0">
              {d.related.map((r) => <div key={r.id} className="md:border-b md:border-rule"><StoryRow story={r} {...ctx} /></div>)}
            </div>
          </section>
        )}
        <p className="mt-12 text-center">
          <Link href={`/${category}`} className="t-meta link-quiet">More from {CATEGORY_LABEL[category]}</Link>
        </p>
      </article>
    </>
  );
}

function sourceNames(sources: SourceRef[]) {
  if (sources.length <= 3) return sources.map((x) => x.name).join(", ");
  return `${sources.slice(0, 3).map((x) => x.name).join(", ")} and ${sources.length - 3} more`;
}

function Block({ label, children, tone, note }: { label: string; children: React.ReactNode; tone?: "accent" | "signal"; note?: string }) {
  const color = tone === "accent" ? "text-accent" : tone === "signal" ? "text-signal" : "text-ink-3";
  return (
    <section className="mt-9">
      <h2 className={`t-kicker ${color}`}>{label}</h2>
      {note && <p className="t-meta mt-0.5 italic">{note}</p>}
      <div className="mt-2.5">{children}</div>
    </section>
  );
}

function Assessment({ d }: { d: StoryDetail }) {
  const s = d.story;
  const rows = [
    ["Impact", d.assessment.impact],
    ["Urgency", d.assessment.urgency],
    ["Reach", d.assessment.reach],
    ["Stage", d.assessment.development],
    ["Outlets", String(s.sourceCount)],
  ];
  return (
    <section aria-labelledby="assess-h" className="rounded-[10px] bg-surface p-5">
      <h2 id="assess-h" className="t-kicker text-ink-3">How ORBIT assessed this</h2>
      <dl className="mt-3 divide-y divide-rule">
        {rows.map(([k, v]) => (
          <div key={k} className="flex justify-between gap-4 py-2 text-[0.9rem]">
            <dt className="text-ink-2">{k}</dt>
            <dd className="text-right font-medium">{v}</dd>
          </div>
        ))}
      </dl>
      {s.reasons.length > 0 && (
        <ul className="mt-4 space-y-1.5">
          {s.reasons.map((r) => (
            <li key={r} className="t-small flex gap-2 text-ink-2">
              <span aria-hidden className="mt-[0.55em] size-1 shrink-0 rounded-full bg-ink-3" />
              {r}
            </li>
          ))}
        </ul>
      )}
      <p className="t-meta mt-4 leading-relaxed">
        {s.synthesized
          ? "Summary, key facts and analysis were drafted by AI from the outlets’ headlines and excerpts only, then checked: any figure not in the reporting was removed. Links go to the original journalism."
          : "This summary is the most credible outlet’s own excerpt; AI-assisted synthesis hasn’t run for this story yet."}{" "}
        <Link href="/about" className="link-quiet text-ink-2">How ORBIT decides</Link>
      </p>
    </section>
  );
}
