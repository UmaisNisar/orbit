"use client";

import Link from "next/link";
import { usePathname, useRouter, useSearchParams } from "next/navigation";
import { useEffect, useRef, useState, useTransition } from "react";
import { IconClose, IconSearch } from "@/components/icons";
import { clearRecentSearches, pushRecentSearch, useRecentSearches } from "@/lib/client-store";

const TYPES = [
  { key: "all", label: "All" },
  { key: "world", label: "World" },
  { key: "tech", label: "Tech" },
  { key: "movie", label: "Film" },
  { key: "tv", label: "TV" },
  { key: "culture", label: "Culture" },
];

/**
 * The query lives in the URL, so results are server-rendered, shareable and survive
 * back navigation. Typing updates it after a short pause; Enter commits immediately.
 */
export function SearchBox() {
  const router = useRouter();
  const pathname = usePathname();
  const params = useSearchParams();
  const q0 = params.get("q") ?? "";
  const type = params.get("type") ?? "all";
  const [q, setQ] = useState(q0);
  const [pending, start] = useTransition();
  const timer = useRef<ReturnType<typeof setTimeout>>(undefined);
  const input = useRef<HTMLInputElement>(null);

  useEffect(() => {
    // Desktop: focus straight away. Phones: also focus, which raises the keyboard as native search does.
    input.current?.focus();
  }, []);

  const push = (value: string, t = type, commit = false) => {
    const next = new URLSearchParams();
    if (value.trim()) next.set("q", value.trim());
    if (t !== "all") next.set("type", t);
    start(() => router.replace(`${pathname}${next.size ? `?${next}` : ""}`, { scroll: false }));
    if (commit) pushRecentSearch(value);
  };

  return (
    <div>
      <form
        role="search"
        onSubmit={(e) => {
          e.preventDefault();
          clearTimeout(timer.current);
          push(q, type, true);
          input.current?.blur();
        }}
        className="relative"
      >
        <label htmlFor="search-input" className="sr-only">Search stories, films and series</label>
        <IconSearch size={20} className="pointer-events-none absolute top-1/2 left-4 -translate-y-1/2 text-ink-3" />
        <input
          id="search-input"
          ref={input}
          type="search"
          inputMode="search"
          enterKeyHint="search"
          autoComplete="off"
          autoCorrect="off"
          spellCheck={false}
          value={q}
          maxLength={100}
          placeholder="Search stories, films and series"
          onChange={(e) => {
            const v = e.target.value;
            setQ(v);
            clearTimeout(timer.current);
            timer.current = setTimeout(() => push(v), 320);
          }}
          onBlur={() => q.trim().length > 1 && pushRecentSearch(q)}
          className="h-13 w-full rounded-full bg-surface pr-12 pl-12 text-[1.05rem] text-ink placeholder:text-ink-3 focus:bg-bg-elev focus:shadow-[0_0_0_1.5px_var(--accent)] focus:outline-none [&::-webkit-search-cancel-button]:hidden"
        />
        {q && (
          <button
            type="button"
            aria-label="Clear search"
            onClick={() => {
              setQ("");
              push("");
              input.current?.focus();
            }}
            className="press absolute top-1/2 right-2 grid size-9 -translate-y-1/2 place-items-center rounded-full text-ink-3 hover:text-ink"
          >
            <IconClose size={18} />
          </button>
        )}
        <span aria-hidden className={`absolute right-12 top-1/2 size-1.5 -translate-y-1/2 rounded-full bg-accent transition-opacity ${pending ? "opacity-100 pulse-dot" : "opacity-0"}`} />
      </form>

      <nav aria-label="Search in" className="no-scrollbar -mx-[var(--gutter)] mt-4 overflow-x-auto px-[var(--gutter)]">
        <ul className="flex gap-2">
          {TYPES.map((t) => (
            <li key={t.key} className="shrink-0">
              <button
                type="button"
                aria-pressed={type === t.key}
                onClick={() => push(q, t.key)}
                className={`press h-9 rounded-full px-4 text-[0.86rem] font-medium transition-colors ${type === t.key ? "bg-ink text-bg" : "bg-surface text-ink-2 hover:text-ink"}`}
              >
                {t.label}
              </button>
            </li>
          ))}
        </ul>
      </nav>
    </div>
  );
}

export function RecentSearches() {
  const recent = useRecentSearches();
  if (recent.length === 0) return null;
  return (
    <section aria-labelledby="recent-h" className="mt-10">
      <div className="flex items-center justify-between">
        <h2 id="recent-h" className="t-kicker text-ink-3">Recent</h2>
        <button type="button" onClick={clearRecentSearches} className="t-meta link-quiet">Clear</button>
      </div>
      <ul className="mt-2 divide-y divide-rule">
        {recent.map((r) => (
          <li key={r}>
            <Link href={`/search?q=${encodeURIComponent(r)}`} replace className="flex items-center gap-3 py-3 text-[1rem] hover:text-accent">
              <IconSearch size={17} className="text-ink-3" />
              {r}
            </Link>
          </li>
        ))}
      </ul>
    </section>
  );
}
