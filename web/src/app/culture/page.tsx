import type { Metadata } from "next";
import Link from "next/link";
import { MobileTopBar } from "@/components/shell/MobileTopBar";
import { TrendLead, TrendTile } from "@/components/trends";
import { DataAsOf, EmptyState, ErrorState } from "@/components/ui";
import { api } from "@/lib/api";
import { renderContext } from "@/lib/context";
import { ago } from "@/lib/format";
import type { TrendCoverage } from "@/lib/types";

export const metadata: Metadata = { title: "Internet Culture" };

export default async function CulturePage() {
  const [res, { now, tz }] = await Promise.all([api.trends(), renderContext()]);

  return (
    <>
      <MobileTopBar title="Culture" />
      <div className="page pb-nav">
        <header className="relative pt-2 pb-7 lg:pt-12 lg:pb-10">
          <div aria-hidden className="motif motif-culture" />
          <p className="t-kicker text-culture">Internet culture</p>
          <h1 className="t-display-xl mt-2">
            What everyone online is <span className="t-trend">talking about</span>
          </h1>
          <p className="t-lede mt-3 max-w-[38rem]">
            The memes, viral moments and phrases worth knowing, each explained from the start. Only what has spread beyond one corner of the internet.
          </p>
          {res.ok && res.data.status.cultureUpdatedAt && (
            <p className="t-meta mt-4">
              {res.data.trends.length} of {res.data.considered} trends looked at this week clear the bar · Updated {ago(res.data.status.cultureUpdatedAt, now, tz).toLowerCase()}
            </p>
          )}
        </header>

        {!res.ok ? (
          <ErrorState message={res.message} retryHref="/culture" />
        ) : res.data.trends.length === 0 ? (
          <EmptyState title="Nothing online has clearly broken through this week">
            <p>ORBIT only lists a trend when there’s evidence it has spread. Quiet weeks happen; this page will fill when something does.</p>
          </EmptyState>
        ) : (
          <>
            <DataAsOf iso={res.data.status.cultureUpdatedAt} />
            {/* Sensitive trends are never given the big lead treatment, even when they're all there is. */}
            {!res.data.trends[0].sensitive && (
              <section aria-label="Biggest trend" className="border-t border-rule pt-8 lg:pt-10">
                <TrendLead trend={res.data.trends[0]} now={now} tz={tz} />
              </section>
            )}
            {res.data.trends.length > (res.data.trends[0].sensitive ? 0 : 1) && (
              <section aria-label="More trends" className={`grid gap-x-7 gap-y-12 border-t border-rule sm:grid-cols-2 lg:grid-cols-3 ${res.data.trends[0].sensitive ? "pt-8" : "mt-12 pt-10"}`}>
                {res.data.trends.slice(res.data.trends[0].sensitive ? 0 : 1).map((t) => <TrendTile key={t.id} trend={t} now={now} tz={tz} />)}
              </section>
            )}
          </>
        )}

        {res.ok && <Coverage coverage={res.data.coverage} />}
      </div>
    </>
  );
}

/** What ORBIT can and can't see, said plainly, so a missing trend isn't mistaken for a quiet internet. */
function Coverage({ coverage }: { coverage: TrendCoverage }) {
  return (
    <aside aria-labelledby="coverage-h" className="mt-16 rounded-[16px] bg-surface p-5 md:p-7">
      <h2 id="coverage-h" className="t-kicker text-ink-3">What ORBIT can see</h2>
      <div className="mt-3 grid gap-6 md:grid-cols-2">
        <ul className="space-y-1.5 text-[0.92rem]">
          {coverage.checked.map((c) => (
            <li key={c} className="flex gap-2"><span aria-hidden className="text-culture">●</span>{c}</li>
          ))}
        </ul>
        <p className="text-[0.92rem] leading-relaxed text-ink-2">
          {coverage.notAvailable.join(", ")} don’t offer open trend data, so ORBIT can’t measure them directly. A trend that lives only there shows up once
          it’s documented or reported elsewhere.
          {coverage.notConfigured.length > 0 && ` Not connected yet: ${coverage.notConfigured.join(", ")}.`}{" "}
          <Link href="/about#culture" className="link-quiet text-ink">How trends qualify</Link>
        </p>
      </div>
    </aside>
  );
}
