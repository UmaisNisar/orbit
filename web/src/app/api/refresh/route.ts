import { revalidateTag } from "next/cache";
import { API_BASE } from "@/lib/api";

/**
 * Manual refresh. Asks the API to run any job whose data is stale (it ignores the
 * request if the data is fresh or a run is already going), then drops the page
 * cache so the reader's next render fetches the current briefing.
 */
export async function POST() {
  let started = false;
  const key = process.env.ORBIT_REFRESH_KEY;
  if (key) {
    try {
      const res = await fetch(`${API_BASE}/api/admin/refresh`, {
        method: "POST",
        headers: { "X-Orbit-Key": key },
        cache: "no-store",
        signal: AbortSignal.timeout(55_000),
      });
      started = res.status === 202;
    } catch {}
  }
  revalidateTag("orbit", { expire: 0 });
  return Response.json({ ok: true, started });
}
