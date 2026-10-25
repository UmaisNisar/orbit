import type { Metadata } from "next";
import Link from "next/link";
import { MobileTopBar } from "@/components/shell/MobileTopBar";
import { api, readerPrefs } from "@/lib/api";
import { renderContext } from "@/lib/context";
import { ago } from "@/lib/format";
import { SettingsForm } from "./SettingsForm";

export const metadata: Metadata = { title: "Settings" };

export default async function SettingsPage() {
  const [prefs, topics, status, { now, tz }] = await Promise.all([readerPrefs(), api.topics(), api.status(), renderContext()]);

  return (
    <>
      <MobileTopBar title="Settings" back="/" alwaysTitle />
      <div className="page pb-nav">
        <div className="mx-auto max-w-3xl pt-2 lg:pt-12">
          <h1 className="t-display-l">Settings</h1>
          <p className="t-small mt-2 mb-10 text-ink-2">Stored on this device in a small cookie. No account needed.</p>

          <SettingsForm initial={prefs} topics={topics.ok ? topics.data : []} />

          <section className="mt-12">
            <h2 className="t-display-s border-t border-rule pt-5">Data & sources</h2>
            {status.ok ? (
              <dl className="mt-4 divide-y divide-rule rounded-2xl bg-surface px-4">
                <Row k="News" v={status.data.data.newsUpdatedAt ? `Updated ${ago(status.data.data.newsUpdatedAt, now, tz).toLowerCase()}` : "Not fetched yet"} />
                <Row k="Film & TV" v={status.data.data.entertainmentUpdatedAt ? `Checked ${ago(status.data.data.entertainmentUpdatedAt, now, tz).toLowerCase()}` : "Not checked yet"} />
                <Row k="Publisher feeds" v={`${status.data.feeds.filter((f) => f.lastSuccessAt && (!f.lastErrorAt || f.lastSuccessAt > f.lastErrorAt)).length} of ${status.data.feeds.length} healthy`} />
                <Row k="AI-assisted summaries" v={status.data.data.aiSynthesis ? "On" : "Off: publisher excerpts shown"} />
                <Row k="Streaming availability" v={status.data.data.streamingAvailability ? "Verified via JustWatch / TMDB" : "Not verified (provider not configured)"} />
              </dl>
            ) : (
              <p className="mt-4 text-ink-2">Status is unavailable: {status.message}</p>
            )}
            <p className="t-small mt-4 text-ink-2">
              <Link href="/about" className="link-quiet text-accent">How ORBIT decides what to show</Link>
            </p>
          </section>
        </div>
      </div>
    </>
  );
}

function Row({ k, v }: { k: string; v: string }) {
  return (
    <div className="flex justify-between gap-4 py-3 text-[0.94rem]">
      <dt className="text-ink-2">{k}</dt>
      <dd className="text-right font-medium">{v}</dd>
    </div>
  );
}
