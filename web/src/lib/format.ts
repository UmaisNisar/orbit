// Time and number formatting. The server renders in the reader's time zone (from a
// cookie the client sets once), so times are right on the first paint.

export const DEFAULT_TZ = "America/Toronto";

export function safeTz(tz: string | undefined | null): string {
  if (!tz) return DEFAULT_TZ;
  try {
    new Intl.DateTimeFormat("en-CA", { timeZone: tz });
    return tz;
  } catch {
    return DEFAULT_TZ;
  }
}

export function timeOfDay(iso: string, tz: string): string {
  return new Intl.DateTimeFormat("en-US", { hour: "numeric", minute: "2-digit", timeZone: tz }).format(new Date(iso));
}

export function dateLine(d: Date, tz: string): string {
  return new Intl.DateTimeFormat("en-US", { weekday: "long", month: "long", day: "numeric", timeZone: tz }).format(d);
}

export function shortDate(iso: string, tz?: string): string {
  // Date-only strings ("2026-10-24") are calendar dates; format them without a zone shift.
  if (/^\d{4}-\d{2}-\d{2}$/.test(iso)) {
    const [y, m, d] = iso.split("-").map(Number);
    return new Intl.DateTimeFormat("en-US", { month: "short", day: "numeric", timeZone: "UTC", year: y !== new Date().getUTCFullYear() ? "numeric" : undefined }).format(new Date(Date.UTC(y, m - 1, d)));
  }
  return new Intl.DateTimeFormat("en-US", { month: "short", day: "numeric", timeZone: tz ?? DEFAULT_TZ }).format(new Date(iso));
}

/** "4 min ago", "3 h ago", "Yesterday", "Oct 21" — relative to render time. */
export function ago(iso: string, now: number, tz: string): string {
  const diff = Math.max(0, now - new Date(iso).getTime());
  const min = Math.round(diff / 60_000);
  if (min < 2) return "Just now";
  if (min < 60) return `${min} min ago`;
  const h = Math.round(min / 60);
  if (h < 24) return `${h} h ago`;
  if (h < 48) return "Yesterday";
  return shortDate(iso, tz);
}

export function greeting(d: Date, tz: string): string {
  const hour = Number(new Intl.DateTimeFormat("en-US", { hour: "numeric", hour12: false, timeZone: tz }).format(d));
  if (hour < 5) return "Late edition";
  if (hour < 12) return "Morning edition";
  if (hour < 17) return "Afternoon edition";
  return "Evening edition";
}

export function compact(n: number): string {
  if (n >= 1_000_000) return `${(n / 1_000_000).toFixed(n >= 10_000_000 ? 0 : 1)}M`;
  if (n >= 10_000) return `${Math.round(n / 1000)}k`;
  if (n >= 1000) return `${(n / 1000).toFixed(1)}k`;
  return String(Math.round(n));
}

export function money(n: number): string {
  if (n >= 1_000_000_000) return `$${(n / 1_000_000_000).toFixed(2).replace(/0$/, "")} billion`;
  return `$${Math.round(n / 1_000_000)} million`;
}

export function runtime(min: number | null): string | null {
  if (!min) return null;
  const h = Math.floor(min / 60);
  const m = min % 60;
  return h ? `${h} h ${m ? `${m} min` : ""}`.trim() : `${m} min`;
}

export function plural(n: number, one: string, many = one + "s") {
  return `${n} ${n === 1 ? one : many}`;
}
