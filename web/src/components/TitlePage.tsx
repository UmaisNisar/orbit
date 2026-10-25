import Link from "next/link";
import { SaveButton, ShareButton, WatchStatusControl } from "@/components/actions";
import { IconExternal } from "@/components/icons";
import { Picture } from "@/components/media";
import { MobileTopBar } from "@/components/shell/MobileTopBar";
import { Sparkline } from "@/components/Sparkline";
import { LabelChip, statusLine, titleHref, titleMeta } from "@/components/titles";
import { EmptyState, ErrorState } from "@/components/ui";
import { api, readerPrefs } from "@/lib/api";
import { compact, money, runtime, shortDate } from "@/lib/format";
import { REGIONS } from "@/lib/prefs";
import type { TitleDetail, TitleKind } from "@/lib/types";

export async function TitlePage({ kind, id }: { kind: TitleKind; id: string }) {
  const [res, prefs] = await Promise.all([api.title(id), readerPrefs()]);
  const base = kind === "movie" ? "/movies" : "/tv";
  const section = kind === "movie" ? "Film" : "TV";

  if (!res.ok) {
    return (
      <div className="screen-room min-h-dvh">
        <MobileTopBar title={section} back={base} alwaysTitle />
        <div className="page pb-nav">
          {res.status === 404 ? (
            <EmptyState title="This title isn’t in ORBIT" action={<Link href={base} className="press inline-flex h-11 items-center rounded-full bg-surface px-5 font-medium">Back to {section}</Link>} />
          ) : (
            <ErrorState message={res.message} retryHref={`${base}/${id}`} />
          )}
        </div>
      </div>
    );
  }

  const d = res.data;
  const t = d.title;
  const region = REGIONS.find((r) => r.code === prefs.region) ?? REGIONS[0];
  const regionProviders = t.providers[region.code] ?? null;
  const justWatch = `https://www.justwatch.com/${region.code.toLowerCase()}/search?q=${encodeURIComponent(t.name)}`;
  const bg = t.backdropUrl ?? t.posterUrl;
  const ev = d.evidence;
  const change = ev.viewsLast7 && ev.viewsPrior ? Math.round(((ev.viewsLast7 - ev.viewsPrior) / ev.viewsPrior) * 100) : null;

  return (
    <div className="screen-room min-h-dvh">
      <MobileTopBar
        title={t.name}
        back={base}
        alwaysTitle
        actions={
          <>
            <ShareButton title={t.name} path={titleHref(t)} variant="icon" />
            <SaveButton title={t} variant="icon" />
          </>
        }
      />

      {/* ── Hero ── */}
      <header className="relative isolate -mt-[calc(var(--topbar-h)+env(safe-area-inset-top))] overflow-hidden pt-[calc(var(--topbar-h)+env(safe-area-inset-top))] lg:mt-0 lg:pt-0">
        <div aria-hidden className="absolute inset-0 -z-10">
          {bg && (
            // eslint-disable-next-line @next/next/no-img-element
            <img src={bg} alt="" referrerPolicy="no-referrer" className={`h-full w-full object-cover ${t.backdropUrl ? "opacity-45" : "scale-125 opacity-40 blur-3xl saturate-150"}`} />
          )}
          <div className="absolute inset-0 bg-[linear-gradient(180deg,rgb(18_17_15/0.2)_0%,rgb(18_17_15/0.75)_55%,var(--bg)_100%)]" />
        </div>
        <div className="page grid gap-6 pt-6 pb-8 md:grid-cols-[15rem_1fr] md:items-end md:gap-10 md:pt-16 md:pb-12">
          <Picture
            src={t.posterUrl}
            alt={`${t.name} poster`}
            ratio="2 / 3"
            priority
            fallback={t.kind}
            className="w-40 rounded-[8px] shadow-[0_30px_70px_-25px_rgb(0_0_0/0.95),0_0_0_0.5px_rgb(255_255_255/0.1)] md:w-full"
            sizes="240px"
          />
          <div>
            <p className="t-kicker text-accent">{d.qualifies ? (t.upcoming ? "Coming soon" : `Worth watching · ${section}`) : `${section} · no longer on the list`}</p>
            <h1 className="t-display-xl mt-2">{t.name}</h1>
            <p className="t-meta mt-3 text-ink-2">{titleMeta(t)}</p>
            {statusLine(t) && <p className="mt-1 text-[0.95rem] font-medium text-ink">{statusLine(t)}{t.network && t.kind === "tv" ? ` on ${t.network}` : ""}</p>}
            <div className="mt-4 flex flex-wrap gap-2">
              {t.labels.map((l) => <LabelChip key={l.key} label={l} size="m" />)}
            </div>
            <div className="mt-6 hidden flex-wrap items-center gap-2 lg:flex">
              <SaveButton title={t} />
              <ShareButton title={t.name} path={titleHref(t)} />
            </div>
          </div>
        </div>
      </header>

      <div className="page pb-nav">
        <div className="grid gap-12 lg:grid-cols-12">
          <div className="lg:col-span-7">
            <div className="max-w-md">
              <WatchStatusControl title={t} />
            </div>

            {t.overview && (
              <Section label="Premise">
                <p className="t-body-serif text-[1.2rem]">{t.overview}</p>
                <p className="t-meta mt-2">{overviewNote(d.overviewSource)} Spoiler-free.</p>
              </Section>
            )}

            <Section label="Why it’s here">
              <ul className="space-y-3">
                {t.reasons.map((r) => (
                  <li key={r} className="flex gap-3 text-[1.02rem] leading-relaxed">
                    <span aria-hidden className="mt-[0.6em] size-1.5 shrink-0 rounded-full bg-accent" />
                    {r}
                  </li>
                ))}
              </ul>
              {t.receptionNote && <p className="mt-4 rounded-lg bg-surface px-4 py-3 text-[0.92rem] text-ink-2">{t.receptionNote}</p>}
              {!d.qualifies && <p className="mt-4 text-[0.92rem] text-ink-2">This title no longer meets ORBIT’s threshold, so it’s not in the current list.</p>}
            </Section>

            {t.reviews.length > 0 && (
              <Section label="Reception">
                <dl className="grid grid-cols-2 gap-4 sm:grid-cols-3">
                  {t.reviews.map((r) => (
                    <div key={r.outlet} className="rounded-[10px] bg-surface p-4">
                      <dd className="font-display text-[2rem] leading-none">{r.display}</dd>
                      <dt className="t-meta mt-2">{r.outlet}{r.asOf ? ` · as of ${shortDate(r.asOf)}` : ""}</dt>
                    </div>
                  ))}
                </dl>
                <p className="t-meta mt-3">
                  {t.kind === "tv" ? "Critic scores are for the series overall as recorded on Wikidata; the viewer rating is for the current season’s episodes." : "Critic scores as recorded on Wikidata."}
                </p>
              </Section>
            )}

            <Section label="Attention">
              {ev.viewsSeries.length > 1 ? (
                <Sparkline values={ev.viewsSeries} endDate={yesterday()} label="Daily English Wikipedia readers, last 30 days" />
              ) : (
                <p className="text-ink-2">No page-view data is available for this title.</p>
              )}
              <dl className="mt-5 grid grid-cols-2 gap-4 sm:grid-cols-3">
                {ev.viewsLast30 != null && <Stat k="Daily readers, 30-day average" v={compact(ev.viewsLast30)} />}
                {change != null && <Stat k="This week vs. before" v={`${change > 0 ? "+" : ""}${change}%`} />}
                {ev.sitelinks != null && <Stat k="Wikipedia languages with an article" v={String(ev.sitelinks)} />}
                {ev.worldwideGross != null && <Stat k={`Worldwide box office${ev.grossAsOf ? ` (${ev.grossAsOf})` : ""}`} v={money(ev.worldwideGross)} />}
                {ev.seasonRating != null && <Stat k={`Season ${t.currentSeason} viewer rating (${ev.seasonRatedEpisodes} episodes)`} v={`${ev.seasonRating.toFixed(1)}/10`} />}
              </dl>
              <p className="t-meta mt-3">
                Page views measure how many people look something up — a public, verifiable sign of interest, not viewership. {t.kind === "tv" ? "Streaming platforms don’t publish comparable viewing figures." : ""}
              </p>
            </Section>
          </div>

          <aside className="space-y-10 lg:col-span-5 lg:pt-0">
            <section aria-labelledby="watch-h" className="rounded-[12px] bg-surface p-5">
              <h2 id="watch-h" className="t-kicker text-ink-3">Where to watch · {region.label}</h2>
              {regionProviders && regionProviders.length > 0 ? (
                <>
                  <ul className="mt-3 flex flex-wrap gap-2">
                    {regionProviders.map((p) => (
                      <li key={p.name} className="flex items-center gap-2 rounded-full bg-bg-elev py-1 pr-3 pl-1 text-[0.86rem]">
                        {p.logoUrl ? (
                          // eslint-disable-next-line @next/next/no-img-element
                          <img src={p.logoUrl} alt="" className="size-6 rounded-full" />
                        ) : null}
                        {p.name}
                        <span className="t-meta">{p.type}</span>
                      </li>
                    ))}
                  </ul>
                  <p className="t-meta mt-3">{d.providersSource}</p>
                </>
              ) : (
                <p className="mt-3 text-[0.95rem] text-ink-2">
                  {t.kind === "tv" && t.network
                    ? `${t.network} carries this series${t.networkIsStreaming ? "" : " in its home market"}. `
                    : t.upcoming ? "Not released yet. " : ""}
                  {regionProviders
                    ? `JustWatch lists no streaming, rental or purchase option in ${region.label} right now.`
                    : `ORBIT hasn’t verified availability in ${region.label}, so it won’t guess.`}
                </p>
              )}
              <a href={justWatch} target="_blank" rel="noopener noreferrer" className="press mt-4 inline-flex h-10 items-center gap-2 rounded-full bg-accent px-4 text-[0.88rem] font-medium text-accent-ink">
                Check JustWatch <IconExternal size={16} />
              </a>
            </section>

            <Details d={d} />

            {d.links.length > 0 && (
              <section aria-labelledby="links-h">
                <h2 id="links-h" className="t-kicker text-ink-3">Elsewhere</h2>
                <ul className="mt-2 divide-y divide-rule">
                  {d.links.filter((l) => !l.label.startsWith("Where to watch")).map((l) => (
                    <li key={l.url}>
                      <a href={l.url} target="_blank" rel="noopener noreferrer" className="flex items-center justify-between py-3 text-[0.95rem] hover:text-accent">
                        {l.label} <IconExternal size={16} className="text-ink-3" />
                      </a>
                    </li>
                  ))}
                </ul>
                {t.imageCredit && <p className="t-meta mt-3">Artwork: {t.imageCredit}</p>}
              </section>
            )}
          </aside>
        </div>
      </div>
    </div>
  );
}

function Details({ d }: { d: TitleDetail }) {
  const t = d.title;
  const rows: [string, string][] = [];
  if (d.directors.length) rows.push([d.directors.length > 1 ? "Directors" : "Director", d.directors.join(", ")]);
  if (d.cast.length) rows.push(["Starring", d.cast.join(", ")]);
  if (t.genres.length) rows.push(["Genre", t.genres.join(", ")]);
  const rt = runtime(t.runtimeMinutes);
  if (rt) rows.push([t.kind === "tv" ? "Episode length" : "Runtime", rt]);
  if (t.kind === "movie" && t.releaseDate) rows.push([t.upcoming ? "Release" : "Released", shortDate(t.releaseDate)]);
  if (t.kind === "tv") {
    if (t.format) rows.push(["Format", t.format]);
    if (d.seasonPremiere) rows.push([`Season ${t.currentSeason} premiere`, shortDate(d.seasonPremiere)]);
    if (t.nextEpisodeDate) rows.push(["Next episode", `${shortDate(t.nextEpisodeDate)}${d.nextEpisodeLabel ? ` · ${d.nextEpisodeLabel}` : ""}`]);
    else if (d.lastEpisodeDate) rows.push(["Latest episode", shortDate(d.lastEpisodeDate)]);
  }
  if (rows.length === 0) return null;
  return (
    <section aria-labelledby="details-h">
      <h2 id="details-h" className="t-kicker text-ink-3">Details</h2>
      <dl className="mt-2 divide-y divide-rule">
        {rows.map(([k, v]) => (
          <div key={k} className="grid grid-cols-[8.5rem_1fr] gap-4 py-3 text-[0.94rem]">
            <dt className="text-ink-3">{k}</dt>
            <dd>{v}</dd>
          </div>
        ))}
      </dl>
    </section>
  );
}

function Section({ label, children }: { label: string; children: React.ReactNode }) {
  return (
    <section className="mt-10">
      <h2 className="t-kicker mb-3 text-ink-3">{label}</h2>
      {children}
    </section>
  );
}

function Stat({ k, v }: { k: string; v: string }) {
  return (
    <div>
      <dd className="font-display text-[1.6rem] leading-none">{v}</dd>
      <dt className="t-meta mt-1.5">{k}</dt>
    </div>
  );
}

function overviewNote(source: string | null) {
  if (source === "ai-premise") return "Premise written by ORBIT from the title’s Wikipedia or TVmaze description.";
  if (source === "tvmaze") return "Summary from TVmaze.";
  if (source === "wikipedia-lead") return "From Wikipedia.";
  return "";
}

function yesterday() {
  const d = new Date(Date.now() - 86_400_000);
  return d.toISOString().slice(0, 10);
}
