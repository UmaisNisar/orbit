// Reader preferences live in a small cookie so the server can render a personalised
// briefing on the first byte, with no client-side reshuffle afterwards.

export type Theme = "system" | "light" | "dark";
export type Depth = "quick" | "deep";
export type Region = "CA" | "US" | "GB" | "AU" | "IN";

export interface Prefs {
  interests: string[];
  suppressed: string[];
  canada: boolean;
  depth: Depth;
  region: Region;
  /** Show the Internet Culture section in the daily brief. */
  culture: boolean;
}

export const PREFS_COOKIE = "orbit-prefs";
export const THEME_COOKIE = "orbit-theme";
export const TZ_COOKIE = "orbit-tz";

export const DEFAULT_PREFS: Prefs = { interests: [], suppressed: [], canada: true, depth: "quick", region: "CA", culture: true };

export const REGIONS: { code: Region; label: string }[] = [
  { code: "CA", label: "Canada" },
  { code: "US", label: "United States" },
  { code: "GB", label: "United Kingdom" },
  { code: "AU", label: "Australia" },
  { code: "IN", label: "India" },
];

const TOPIC_RX = /^[a-z]{2,16}$/;

export function parsePrefs(raw: string | undefined | null): Prefs {
  if (!raw) return DEFAULT_PREFS;
  try {
    const v = JSON.parse(decodeURIComponent(raw)) as Partial<{ i: string[]; s: string[]; c: number; d: string; r: string; ic: number }>;
    const list = (x: unknown) => (Array.isArray(x) ? x.filter((t): t is string => typeof t === "string" && TOPIC_RX.test(t)).slice(0, 25) : []);
    return {
      interests: list(v.i),
      suppressed: list(v.s),
      canada: v.c !== 0,
      depth: v.d === "deep" ? "deep" : "quick",
      region: REGIONS.some((r) => r.code === v.r) ? (v.r as Region) : "CA",
      culture: v.ic !== 0,
    };
  } catch {
    return DEFAULT_PREFS;
  }
}

export function serializePrefs(p: Prefs): string {
  return encodeURIComponent(
    JSON.stringify({ i: p.interests, s: p.suppressed, c: p.canada ? 1 : 0, d: p.depth, r: p.region, ic: p.culture ? 1 : 0 }),
  );
}

export function parseTheme(raw: string | undefined | null): Theme {
  return raw === "light" || raw === "dark" ? raw : "system";
}

/** Query string the API understands for personalisation. Sorted so cache keys are stable. */
export function prefsQuery(p: Prefs): string {
  const q = new URLSearchParams();
  if (p.interests.length) q.set("interests", [...p.interests].sort().join(","));
  if (p.suppressed.length) q.set("suppress", [...p.suppressed].sort().join(","));
  if (!p.canada) q.set("canada", "0");
  return q.toString();
}
