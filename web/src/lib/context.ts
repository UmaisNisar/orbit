import "server-only";
import { cookies } from "next/headers";
import { safeTz } from "./format";
import { TZ_COOKIE } from "./prefs";

/** Render-time context: the clock and the reader's time zone. */
export async function renderContext() {
  const tz = safeTz(decodeURIComponent((await cookies()).get(TZ_COOKIE)?.value ?? ""));
  return { now: Date.now(), tz };
}
