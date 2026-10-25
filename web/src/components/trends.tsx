import Link from "next/link";
import { Picture } from "@/components/media";
import { ago } from "@/lib/format";
import type { SignalDto, TrendCard, TrendKind, TrendStatus } from "@/lib/types";

export const trendHref = (t: Pick<TrendCard, "id">) => `/culture/${t.id}`;

const KIND: Record<TrendKind, string> = {
  meme: "Meme",
  "viral-moment": "Viral moment",
  slang: "Slang",
  "creator-trend": "Creator trend",
  "online-controversy": "Online controversy",
};

const STATUS: Record<TrendStatus, { label: string; glyph: string; hint: string }> = {
  emerging: { label: "Emerging", glyph: "◔", hint: "First reported in the last few days, with early signs of growth" },
  spreading: { label: "Spreading", glyph: "↗", hint: "Measured growth on at least one platform, and coverage beyond its origin" },
  widespread: { label: "Widespread", glyph: "◉", hint: "Covered by several outlets and trending on more than one platform" },
  fading: { label: "Fading", glyph: "◌", hint: "No new reporting for days and signals have cooled" },
  resurfacing: { label: "Resurfacing", glyph: "↺", hint: "An older meme that reporting says is back in use" },
};

const PLATFORM: Record<string, string> = {
  bluesky: "Bluesky",
  mastodon: "Mastodon",
  "google-trends": "Google",
  reddit: "Reddit",
};

export const kindLabel = (k: TrendKind | null) => (k ? KIND[k] : "Internet culture");

/** Status is shown only when the data supports one; the hint says what it's based on. */
export function StatusChip({ status, size = "s" }: { status: TrendStatus | null; size?: "s" | "m" }) {
  if (!status) return null;
  const s = STATUS[status];
  return (
    <span
      title={s.hint}
      className={`inline-flex items-center gap-1.5 whitespace-nowrap rounded-full bg-culture-soft font-semibold text-culture ${size === "s" ? "h-6 px-2.5 text-[0.7rem]" : "h-7 px-3 text-[0.78rem]"}`}
    >
      <span aria-hidden>{s.glyph}</span>
      {s.label}
    </span>
  );
}

export function statusHint(status: TrendStatus | null) {
  return status ? STATUS[status].hint : null;
}

/** "Know Your Meme · 3 outlets · Bluesky, Google" — where the evidence comes from, at a glance. */
export function EvidenceLine({ trend, now, tz, className = "" }: { trend: TrendCard; now: number; tz: string; className?: string }) {
  const platforms = [...new Set(trend.signals.map((s) => PLATFORM[s.platform] ?? s.platform))];
  const parts: string[] = [];
  if (trend.documentedByKym) parts.push("Know Your Meme");
  if (trend.sourceCount > (trend.documentedByKym ? 1 : 0))
    parts.push(trend.sourceCount === 1 ? trend.sources[0]?.name ?? "1 outlet" : `${trend.sourceCount} outlets`);
  if (platforms.length) parts.push(`trending on ${platforms.join(", ")}`);
  return (
    <p className={`t-meta flex flex-wrap items-center gap-x-1.5 ${className}`}>
      <span>{parts.join(" · ")}</span>
      <span aria-hidden>·</span>
      <time dateTime={trend.lastReportAt}>{ago(trend.lastReportAt, now, tz)}</time>
    </p>
  );
}

function Kicker({ trend }: { trend: TrendCard }) {
  return (
    <div className="flex flex-wrap items-center gap-2">
      <span className="t-kicker text-culture">{kindLabel(trend.kind)}</span>
      <StatusChip status={trend.status} />
      {trend.sensitive && <span className="t-kicker text-ink-3">Context</span>}
    </div>
  );
}

/** The day's lead trend: image-led, with the explanation beside it on desktop. */
export function TrendLead({ trend, now, tz }: { trend: TrendCard; now: number; tz: string }) {
  return (
    <article className="hover-lift group relative grid gap-5 md:grid-cols-12 md:gap-9">
      <div className="md:col-span-7">
        <Picture src={trend.imageUrl} alt="" ratio="4 / 3" priority fallback="culture" credit={trend.imageCredit} className="rounded-[16px]" sizes="(min-width: 768px) 56vw, 100vw" />
      </div>
      <div className="flex flex-col justify-center md:col-span-5">
        <Kicker trend={trend} />
        <h2 className="t-trend mt-3 text-[clamp(1.9rem,1.4rem+1.8vw,2.9rem)] leading-[1.05]">
          <Link href={trendHref(trend)} className="hover-title transition-colors after:absolute after:inset-0">{trend.name}</Link>
        </h2>
        <p className="t-lede mt-4">{trend.summary}</p>
        <EvidenceLine trend={trend} now={now} tz={tz} className="mt-5" />
      </div>
    </article>
  );
}

/** Grid card on the Culture page. */
export function TrendTile({ trend, now, tz }: { trend: TrendCard; now: number; tz: string }) {
  return (
    <article className="hover-lift group relative flex flex-col">
      <Picture src={trend.imageUrl} alt="" ratio="4 / 3" fallback="culture" className="rounded-[14px]" sizes="(min-width: 1024px) 30vw, (min-width: 640px) 45vw, 100vw" />
      <div className="mt-4">
        <Kicker trend={trend} />
      </div>
      <h3 className="t-trend mt-2 text-[1.45rem] leading-[1.12]">
        <Link href={trendHref(trend)} className="hover-title transition-colors after:absolute after:inset-0">{trend.name}</Link>
      </h3>
      <p className="t-body mt-2 line-clamp-3 text-ink-2">{trend.summary}</p>
      <EvidenceLine trend={trend} now={now} tz={tz} className="mt-3" />
    </article>
  );
}

/** Compact row for the daily brief: small square image, name, one line of what it is. */
export function TrendRow({ trend, now, tz }: { trend: TrendCard; now: number; tz: string }) {
  return (
    <article className="hover-lift group relative grid grid-cols-[5.25rem_1fr] items-start gap-4 md:grid-cols-1 md:gap-0">
      <Picture src={trend.imageUrl} alt="" ratio="1 / 1" fallback="culture" className="rounded-[14px] md:aspect-[4/3]!" sizes="(min-width: 768px) 30vw, 90px" />
      <div className="min-w-0 md:mt-4">
        <Kicker trend={trend} />
        <h3 className="t-trend mt-1.5 text-[1.28rem] leading-[1.15] md:text-[1.4rem]">
          <Link href={trendHref(trend)} className="hover-title transition-colors after:absolute after:inset-0">{trend.name}</Link>
        </h3>
        <p className="t-small mt-1.5 line-clamp-3 text-ink-2">{trend.summary}</p>
        <EvidenceLine trend={trend} now={now} tz={tz} className="mt-2" />
      </div>
    </article>
  );
}

export function platformName(p: string) {
  return PLATFORM[p] ?? p;
}

export function SignalRow({ s }: { s: SignalDto }) {
  const body = (
    <>
      <span className="flex items-center gap-2">
        <span className="font-medium">{s.label}</span>
        {s.rising && <span className="rounded-full bg-culture-soft px-2 py-px text-[0.68rem] font-semibold text-culture">Rising</span>}
      </span>
      <span className="t-small mt-0.5 block text-ink-2">{s.detail}</span>
    </>
  );
  return s.url ? (
    <a href={s.url} target="_blank" rel="noopener noreferrer" className="block py-3 hover:text-accent">{body}</a>
  ) : (
    <div className="py-3">{body}</div>
  );
}
