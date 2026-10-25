import "server-only";
import { cookies } from "next/headers";
import { parsePrefs, PREFS_COOKIE, prefsQuery, type Prefs } from "./prefs";
import type {
  Briefing, Category, Methodology, SearchResults, StoryDetail, StoryFeed, SystemStatus, TitleDetail, TitleFeed, TitleKind, TopicInfo,
  TrendDetail, TrendFeed,
} from "./types";

const BASE = (process.env.ORBIT_API_URL ?? "http://localhost:5080").replace(/\/$/, "");

export class ApiError extends Error {
  constructor(public status: number, message: string) {
    super(message);
  }
}

export type Result<T> = { ok: true; data: T } | { ok: false; status: number; message: string };

/**
 * Every read goes through Next's persistent fetch cache with a short revalidate window.
 * When the window lapses, readers get the cached copy immediately while a fresh one is
 * fetched in the background — so the API waking from sleep never blocks a page.
 */
async function get<T>(path: string, revalidate: number, tags: string[] = []): Promise<Result<T>> {
  try {
    const res = await fetch(`${BASE}${path}`, {
      next: { revalidate, tags: ["orbit", ...tags] },
      headers: { Accept: "application/json" },
      signal: AbortSignal.timeout(58_000),
    });
    if (!res.ok) {
      let message = res.statusText;
      try {
        const body = (await res.json()) as { error?: string; title?: string };
        message = body.error ?? body.title ?? message;
      } catch {}
      return { ok: false, status: res.status, message };
    }
    return { ok: true, data: (await res.json()) as T };
  } catch (e) {
    const message = e instanceof Error && e.name === "TimeoutError" ? "The ORBIT service took too long to respond." : "The ORBIT service is unreachable.";
    return { ok: false, status: 503, message };
  }
}

export async function readerPrefs(): Promise<Prefs> {
  const jar = await cookies();
  return parsePrefs(jar.get(PREFS_COOKIE)?.value);
}

function withPrefs(path: string, prefs: Prefs, extra: Record<string, string | number | undefined> = {}) {
  const q = new URLSearchParams(prefsQuery(prefs));
  for (const [k, v] of Object.entries(extra)) if (v !== undefined && v !== "") q.set(k, String(v));
  const s = q.toString();
  return s ? `${path}?${s}` : path;
}

export const api = {
  briefing: (prefs: Prefs, depth: "quick" | "deep") =>
    get<Briefing>(withPrefs("/api/briefing", prefs, { depth, culture: prefs.culture ? undefined : "0" }), 120, ["briefing"]),
  trends: () => get<TrendFeed>("/api/trends", 300, ["trends"]),
  trend: (id: string) => get<TrendDetail>(`/api/trends/${encodeURIComponent(id)}`, 300, ["trends"]),
  stories: (category: Category, prefs: Prefs, topic?: string, page = 1) =>
    get<StoryFeed>(withPrefs("/api/stories", prefs, { category, topic, page, pageSize: 30 }), 120, ["stories"]),
  story: (id: string) => get<StoryDetail>(`/api/stories/${encodeURIComponent(id)}`, 300, ["story"]),
  titles: (kind: TitleKind) => get<TitleFeed>(`/api/titles?kind=${kind}`, 900, ["titles"]),
  title: (id: string) => get<TitleDetail>(`/api/titles/${encodeURIComponent(id)}`, 900, ["titles"]),
  search: (q: string, type?: string) =>
    get<SearchResults>(`/api/search?q=${encodeURIComponent(q)}${type && type !== "all" ? `&type=${type}` : ""}`, 60, ["search"]),
  // Versioned so a renamed topic replaces the cached list instead of waiting out the day.
  topics: () => get<TopicInfo[]>("/api/topics?v=2", 86_400),
  methodology: () => get<Methodology>("/api/methodology", 3_600),
  status: () => get<SystemStatus>("/api/status", 60, ["status"]),
};

export const API_BASE = BASE;
