import type { Metadata } from "next";
import Link from "next/link";
import { Suspense } from "react";
import { Picture } from "@/components/media";
import { RecentSearches, SearchBox } from "@/components/SearchBox";
import { MobileTopBar } from "@/components/shell/MobileTopBar";
import { CATEGORY_LABEL, EmptyState } from "@/components/ui";
import { api } from "@/lib/api";
import { renderContext } from "@/lib/context";
import { ago } from "@/lib/format";
import type { SearchHit } from "@/lib/types";

export const metadata: Metadata = { title: "Search" };

export default async function SearchPage({ searchParams }: PageProps<"/search">) {
  const sp = await searchParams;
  const q = typeof sp.q === "string" ? sp.q.slice(0, 100) : "";
  const type = typeof sp.type === "string" ? sp.type : "all";

  return (
    <>
      <MobileTopBar title="Search" back="/" alwaysTitle />
      <div className="page pb-nav">
        <div className="mx-auto max-w-3xl pt-2 lg:pt-12">
          <h1 className="t-display-l mb-5 hidden lg:block">Search</h1>
          <Suspense>
            <SearchBox />
          </Suspense>
          {q.length >= 2 ? <Results q={q} type={type} /> : <Suggestions />}
        </div>
      </div>
    </>
  );
}

async function Results({ q, type }: { q: string; type: string }) {
  const res = await api.search(q, type);
  const { now, tz } = await renderContext();
  if (!res.ok) return <EmptyState title="Search is unavailable right now"><p>{res.message}</p></EmptyState>;
  const hits = res.data.hits;
  if (hits.length === 0) {
    return (
      <EmptyState title={`Nothing in ORBIT matches “${q}”`}>
        <p>ORBIT keeps three weeks of stories that cleared its bar, and the films and series currently on its lists. Try a broader word, or a person, place or company.</p>
      </EmptyState>
    );
  }
  const groups: [string, SearchHit[]][] = [
    ["Stories", hits.filter((h) => h.type === "story")],
    ["Internet culture", hits.filter((h) => h.type === "trend")],
    ["Film", hits.filter((h) => h.type === "movie")],
    ["TV", hits.filter((h) => h.type === "tv")],
  ];
  return (
    <div className="mt-8" aria-live="polite">
      <p className="t-meta">{hits.length} {hits.length === 1 ? "result" : "results"} for “{q}”</p>
      {groups.filter(([, list]) => list.length > 0).map(([label, list]) => (
        <section key={label} aria-label={label} className="mt-6">
          <h2 className="t-kicker border-t-2 border-ink pt-3">{label}</h2>
          <ul className="divide-y divide-rule">
            {list.map((h) => (
              <li key={h.id}>
                <Link href={href(h)} className="group grid grid-cols-[1fr_auto] items-start gap-4 py-4">
                  <span className="min-w-0">
                    {h.category && (
                      <span className={`t-kicker ${h.category === "world" ? "text-world" : h.category === "tech" ? "text-tech" : "text-culture"}`}>
                        {h.category === "culture" ? "Internet culture" : CATEGORY_LABEL[h.category]}
                      </span>
                    )}
                    <span className="t-headline mt-1 block font-display group-hover:text-accent">{h.title}</span>
                    {h.subtitle && <span className="t-small mt-1 line-clamp-2 block text-ink-2">{h.subtitle}</span>}
                    {h.type === "story" && h.date && <span className="t-meta mt-1 block">{ago(h.date, now, tz)}</span>}
                  </span>
                  {h.imageUrl && (
                    <Picture
                      src={h.imageUrl}
                      alt=""
                      ratio={h.type === "movie" || h.type === "tv" ? "2 / 3" : "1 / 1"}
                      fallback={h.type === "trend" ? "culture" : h.type === "story" ? (h.category === "tech" ? "tech" : "world") : h.type}
                      className={`${h.type === "trend" ? "rounded-[12px]" : "rounded-[8px]"} ${h.type === "movie" || h.type === "tv" ? "w-12" : "w-16"}`}
                      sizes="64px"
                    />
                  )}
                </Link>
              </li>
            ))}
          </ul>
        </section>
      ))}
    </div>
  );
}

async function Suggestions() {
  const topics = await api.topics();
  return (
    <>
      <RecentSearches />
      {topics.ok && (
        <section aria-labelledby="browse-h" className="mt-10">
          <h2 id="browse-h" className="t-kicker text-ink-3">Browse by topic</h2>
          {(["world", "tech"] as const).map((cat) => (
            <div key={cat} className="mt-4">
              <p className={`t-small mb-2 font-semibold ${cat === "world" ? "text-world" : "text-tech"}`}>{CATEGORY_LABEL[cat]}</p>
              <ul className="flex flex-wrap gap-2">
                {topics.data.filter((t) => t.category === cat).map((t) => (
                  <li key={t.key}>
                    <Link href={`/${cat}?topic=${t.key}`} className="press inline-flex h-9 items-center rounded-full bg-surface px-4 text-[0.86rem] text-ink-2 hover:text-ink">
                      {t.label}
                    </Link>
                  </li>
                ))}
              </ul>
            </div>
          ))}
        </section>
      )}
    </>
  );
}

function href(h: SearchHit) {
  if (h.type === "story") return `/${h.category ?? "world"}/${h.id}`;
  if (h.type === "trend") return `/culture/${h.id}`;
  return `/${h.type === "movie" ? "movies" : "tv"}/${h.id}`;
}
