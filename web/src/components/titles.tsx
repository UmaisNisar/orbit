import Link from "next/link";
import { Picture } from "@/components/media";
import { runtime, shortDate } from "@/lib/format";
import type { LabelDto, TitleCard } from "@/lib/types";

export const titleHref = (t: Pick<TitleCard, "id" | "kind">) => `/${t.kind === "movie" ? "movies" : "tv"}/${t.id}`;

/** Label chip. Each kind of relevance has its own mark so "hit" and "acclaimed" never blur together. */
export function LabelChip({ label, size = "s" }: { label: LabelDto; size?: "s" | "m" }) {
  const glyph: Record<string, string> = {
    commercialHit: "◆",
    criticallyAcclaimed: "✦",
    audienceFavourite: "♥",
    culturalPhenomenon: "◉",
    risingInterest: "↗",
    anticipated: "◷",
    acclaimedSeason: "✦",
    majorNewSeason: "●",
    widelyFollowed: "◉",
  };
  return (
    <span
      className={`inline-flex max-w-full items-center gap-1.5 whitespace-nowrap rounded-full border border-rule-strong font-medium text-ink ${
        size === "s" ? "h-6 px-2.5 text-[0.7rem]" : "h-7 px-3 text-[0.78rem]"
      }`}
    >
      <span aria-hidden className="text-accent">{glyph[label.key] ?? "•"}</span>
      <span className="truncate">{label.label}</span>
    </span>
  );
}

export function titleMeta(t: TitleCard): string {
  const parts: string[] = [];
  if (t.kind === "movie") {
    if (t.year) parts.push(String(t.year));
    if (t.genres.length) parts.push(t.genres.slice(0, 2).join(", "));
    const rt = runtime(t.runtimeMinutes);
    if (rt) parts.push(rt);
  } else {
    if (t.network) parts.push(t.network);
    if (t.currentSeason) parts.push(`Season ${t.currentSeason}`);
    if (t.genres.length) parts.push(t.genres.slice(0, 2).join(", "));
  }
  return parts.join(" · ");
}

export function statusLine(t: TitleCard): string | null {
  if (t.kind === "movie") {
    if (t.upcoming && t.releaseDate) return `Opens ${shortDate(t.releaseDate)}`;
    if (t.status === "Released" && t.releaseDate) return `Released ${shortDate(t.releaseDate)}`;
    return t.status;
  }
  return t.status;
}

/** Poster-led card for the Film and TV grids and the briefing's Screen band. */
export function PosterCard({ title, priority = false, compact = false }: { title: TitleCard; priority?: boolean; compact?: boolean }) {
  const primary = title.labels[0];
  return (
    <article className="hover-lift group relative flex flex-col">
      <Picture
        src={title.posterUrl}
        alt={`${title.name} poster`}
        ratio="2 / 3"
        priority={priority}
        fallback={title.kind}
        className="rounded-[6px] shadow-[0_18px_40px_-18px_rgb(0_0_0/0.7),0_0_0_0.5px_rgb(255_255_255/0.08)]"
        sizes="(min-width: 1024px) 220px, 45vw"
      />
      <div className="mt-3 min-w-0">
        {primary && !compact && <div className="mb-2"><LabelChip label={primary} /></div>}
        <h3 className="font-display text-[1.12rem] leading-tight font-medium">
          <Link href={titleHref(title)} className="hover-title transition-colors after:absolute after:inset-0">
            {title.name}
          </Link>
        </h3>
        <p className="t-meta mt-1 truncate">{titleMeta(title)}</p>
        {!compact && title.reasons[0] && <p className="mt-2 line-clamp-3 text-[0.84rem] leading-snug text-ink-2">{title.reasons[0]}</p>}
        {compact && primary && <p className="mt-1 text-[0.78rem] text-accent">{primary.label}</p>}
      </div>
    </article>
  );
}

/** Reviews as attributed figures, never a blended "ORBIT score". */
export function ReviewLine({ title, className = "" }: { title: TitleCard; className?: string }) {
  if (title.reviews.length === 0) return null;
  return (
    <dl className={`flex flex-wrap gap-x-5 gap-y-2 ${className}`}>
      {title.reviews.map((r) => (
        <div key={r.outlet} className="flex items-baseline gap-1.5">
          <dt className="sr-only">{r.outlet}</dt>
          <dd className="font-display text-[1.25rem] leading-none">{r.display}</dd>
          <span aria-hidden className="t-meta">{r.outlet}</span>
        </div>
      ))}
    </dl>
  );
}

/** Featured title: cinematic, backdrop-led when there is one, poster glow when there isn't. */
export function TitleFeature({ title }: { title: TitleCard }) {
  const bg = title.backdropUrl ?? title.posterUrl;
  return (
    <article className="hover-lift group relative isolate overflow-hidden rounded-[6px] md:rounded-[10px]">
      <div aria-hidden className="absolute inset-0 -z-10">
        {bg && (
          // eslint-disable-next-line @next/next/no-img-element
          <img
            src={bg}
            alt=""
            referrerPolicy="no-referrer"
            className={`h-full w-full object-cover ${title.backdropUrl ? "opacity-70" : "scale-125 opacity-55 blur-2xl saturate-150"}`}
          />
        )}
        <div className="absolute inset-0 bg-[linear-gradient(90deg,rgb(18_17_15/0.96)_0%,rgb(18_17_15/0.82)_45%,rgb(18_17_15/0.35)_100%)] max-md:bg-[linear-gradient(0deg,rgb(18_17_15/0.97)_35%,rgb(18_17_15/0.55)_100%)]" />
      </div>
      <div className="grid grid-cols-[6.5rem_1fr] gap-x-4 gap-y-5 p-5 pt-6 md:grid-cols-[13rem_1fr] md:items-end md:gap-9 md:p-9 md:pt-24">
        <Picture
          src={title.posterUrl}
          alt={`${title.name} poster`}
          ratio="2 / 3"
          priority
          fallback={title.kind}
          className="rounded-[6px] shadow-[0_24px_60px_-20px_rgb(0_0_0/0.9)] md:row-span-2"
          sizes="220px"
        />
        <div className="self-end md:self-auto">
          <div className="mb-3 hidden flex-wrap gap-2 md:flex">
            {title.labels.map((l) => <LabelChip key={l.key} label={l} size="m" />)}
          </div>
          <p className="t-kicker mb-1.5 text-accent md:hidden">{title.labels[0]?.label}</p>
          <h2 className="t-display-l">
            <Link href={titleHref(title)} className="after:absolute after:inset-0">{title.name}</Link>
          </h2>
          <p className="t-meta mt-2 text-ink-2">{titleMeta(title)}{statusLine(title) ? ` · ${statusLine(title)}` : ""}</p>
        </div>
        <div className="col-span-2 max-w-2xl md:col-span-1 md:col-start-2">
          {title.overview && <p className="t-lede line-clamp-3 text-ink-2 max-md:text-[1rem]">{title.overview}</p>}
          {title.reasons[0] && <p className="mt-3 text-[0.95rem] text-ink">{title.reasons[0]}</p>}
          <ReviewLine title={title} className="mt-4" />
        </div>
      </div>
    </article>
  );
}
