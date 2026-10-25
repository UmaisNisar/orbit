import Link from "next/link";
import type { ReactNode } from "react";
import { OrbitMark } from "@/components/icons";
import type { Category, DataStatus, SourceRef, StoryCard, TopicRef } from "@/lib/types";

export const CATEGORY_LABEL: Record<Category, string> = { world: "World", tech: "Tech" };

export function Kicker({ category, topics, developing, canada, className = "" }: {
  category?: Category;
  topics?: TopicRef[];
  developing?: boolean;
  canada?: boolean;
  className?: string;
}) {
  const topic = topics?.find((t) => t.key !== "canada") ?? topics?.[0];
  return (
    <p className={`t-kicker flex flex-wrap items-center gap-x-2 gap-y-1 ${className}`}>
      {developing && (
        <span className="inline-flex items-center gap-1.5 text-signal">
          <span aria-hidden className="pulse-dot size-[7px] rounded-full bg-signal" />
          Developing
        </span>
      )}
      {category && <span className={category === "world" ? "text-world" : "text-tech"}>{CATEGORY_LABEL[category]}</span>}
      {topic && (
        <>
          <span aria-hidden className="text-ink-3">/</span>
          <span className="text-ink-3">{topic.label}</span>
        </>
      )}
      {canada && topic?.key !== "canada" && (
        <>
          <span aria-hidden className="text-ink-3">/</span>
          <span className="text-ink-3">Canada</span>
        </>
      )}
    </p>
  );
}

/** "BBC News, The Guardian and 5 more" — the most credible outlets first. */
export function sourceSummary(sources: SourceRef[], count: number, max = 2): string {
  if (count === 0 || sources.length === 0) return "";
  const named = sources.slice(0, max).map((s) => s.name);
  const rest = count - named.length;
  if (rest <= 0) return named.join(" and ");
  return `${named.join(", ")} and ${rest} more`;
}

export function StoryMeta({ story, ago, className = "" }: { story: StoryCard; ago: string; className?: string }) {
  const summary = sourceSummary(story.sources, story.sourceCount);
  return (
    <p className={`t-meta flex flex-wrap items-center gap-x-1.5 ${className}`}>
      {summary && <span>{summary}</span>}
      {summary && <span aria-hidden>·</span>}
      <time dateTime={story.lastReportAt}>{ago}</time>
    </p>
  );
}

export function SectionHeader({ title, kicker, aside, id, tone = "ink" }: { title: string; kicker?: string; aside?: ReactNode; id?: string; tone?: "ink" | "world" | "tech" | "film" | "tv" }) {
  const border = { ink: "border-ink", world: "border-world", tech: "border-tech", film: "border-film", tv: "border-tv" }[tone];
  return (
    <div className={`flex items-end justify-between gap-4 border-t-2 ${border} pt-3`}>
      <div>
        {kicker && <p className="t-kicker mb-1 text-ink-3">{kicker}</p>}
        <h2 id={id} className="t-display-s">{title}</h2>
      </div>
      {aside && <div className="shrink-0 pb-0.5">{aside}</div>}
    </div>
  );
}

export function WhyItMatters({ text, className = "" }: { text: string; className?: string }) {
  return (
    <div className={`border-l-2 border-accent pl-3.5 ${className}`}>
      <p className="t-kicker mb-1 text-accent">Why it matters</p>
      <p className="t-body text-ink">{text}</p>
    </div>
  );
}

export function EmptyState({ title, children, action }: { title: string; children?: ReactNode; action?: ReactNode }) {
  return (
    <div className="flex min-h-[18rem] flex-col items-center justify-center px-6 py-14 text-center">
      <OrbitMark size={40} className="mb-5 text-ink-3" />
      <h2 className="t-display-s max-w-md">{title}</h2>
      {children && <div className="t-body mt-2 max-w-md text-ink-2">{children}</div>}
      {action && <div className="mt-6">{action}</div>}
    </div>
  );
}

export function ErrorState({ message, retryHref }: { message: string; retryHref: string }) {
  return (
    <EmptyState
      title="ORBIT couldn’t reach its newsroom"
      action={
        <Link href={retryHref} prefetch={false} className="press inline-flex h-11 items-center rounded-full bg-accent px-5 font-medium text-accent-ink">
          Try again
        </Link>
      }
    >
      <p>{message} Nothing here is out of date or invented; it just didn’t load. If you’ve been here before, your last brief may still be available offline.</p>
    </EmptyState>
  );
}

/** Data-quality notices (stale data, providers not configured). Quiet, never alarming. */
export function StatusNotices({ status, only }: { status: DataStatus; only?: "stale" | "all" }) {
  const notices = only === "stale" ? status.notices.filter((n) => n.startsWith("News")) : status.notices;
  if (status.mode === "demo") {
    return (
      <p role="note" className="rounded-xl bg-warn-soft px-4 py-3 text-[0.9rem] text-warn">
        Demo data: these stories and titles are fictional examples, not real news.
      </p>
    );
  }
  if (notices.length === 0) return null;
  return (
    <ul role="note" className="space-y-1">
      {notices.map((n) => (
        <li key={n} className="t-meta flex items-start gap-2">
          <span aria-hidden className="mt-[0.45em] size-1.5 shrink-0 rounded-full bg-warn" />
          {n}
        </li>
      ))}
    </ul>
  );
}

export function Segmented<T extends string>({ value, options, label }: { value: T; options: { value: T; label: string; href: string }[]; label: string }) {
  return (
    <nav aria-label={label} className="inline-grid grid-flow-col rounded-full bg-surface p-[3px]">
      {options.map((o) => (
        <Link
          key={o.value}
          href={o.href}
          replace
          scroll={false}
          aria-current={o.value === value ? "true" : undefined}
          className={`press grid h-9 min-w-[5.25rem] place-items-center rounded-full px-4 text-[0.86rem] font-medium transition-colors ${
            o.value === value ? "bg-bg-elev text-ink shadow-[0_1px_2px_rgb(0_0_0/0.08),0_0_0_0.5px_var(--rule)]" : "text-ink-2 hover:text-ink"
          }`}
        >
          {o.label}
        </Link>
      ))}
    </nav>
  );
}

export function DataAsOf({ iso }: { iso: string | null | undefined }) {
  return iso ? <meta name="orbit-data-as-of" content={iso} /> : null;
}
