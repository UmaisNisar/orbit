"use client";

import { useId, useRef, useState } from "react";
import { compact } from "@/lib/format";

/**
 * Daily Wikipedia readers over the last N days. One series, so no legend — the heading
 * names it. A crosshair and tooltip follow the pointer (or arrow keys), and a visually
 * hidden table carries the same numbers for screen readers.
 */
export function Sparkline({ values, endDate, label }: { values: number[]; endDate: string; label: string }) {
  const [hover, setHover] = useState<number | null>(null);
  const ref = useRef<SVGSVGElement>(null);
  const id = useId();
  if (values.length < 2) return null;

  const W = 600;
  const H = 120;
  const pad = { t: 10, b: 6 };
  const max = Math.max(...values, 1);
  const x = (i: number) => (i / (values.length - 1)) * W;
  const y = (v: number) => pad.t + (1 - v / max) * (H - pad.t - pad.b);
  const line = values.map((v, i) => `${i ? "L" : "M"}${x(i).toFixed(1)},${y(v).toFixed(1)}`).join("");
  const area = `${line}L${W},${H}L0,${H}Z`;

  const end = new Date(endDate + "T12:00:00Z");
  const dayLabel = (i: number) =>
    new Intl.DateTimeFormat("en-US", { month: "short", day: "numeric", timeZone: "UTC" }).format(
      new Date(end.getTime() - (values.length - 1 - i) * 86_400_000),
    );

  const pick = (clientX: number) => {
    const r = ref.current?.getBoundingClientRect();
    if (!r) return;
    const i = Math.round(((clientX - r.left) / r.width) * (values.length - 1));
    setHover(Math.max(0, Math.min(values.length - 1, i)));
  };
  const peak = values.indexOf(max);

  return (
    <figure aria-labelledby={`${id}-cap`}>
      <figcaption id={`${id}-cap`} className="t-meta mb-2 flex justify-between">
        <span>{label}</span>
        <span>
          {hover !== null ? (
            <>
              <span className="font-medium text-ink">{values[hover].toLocaleString()}</span> on {dayLabel(hover)}
            </>
          ) : (
            <>Peak {compact(max)} on {dayLabel(peak)}</>
          )}
        </span>
      </figcaption>
      <div className="relative h-24">
      <svg
        ref={ref}
        viewBox={`0 0 ${W} ${H}`}
        preserveAspectRatio="none"
        className="absolute inset-0 block h-full w-full touch-pan-y outline-none"
        role="img"
        aria-label={`${label}: from ${values[0].toLocaleString()} to ${values[values.length - 1].toLocaleString()}, peaking at ${max.toLocaleString()}.`}
        tabIndex={0}
        onPointerMove={(e) => pick(e.clientX)}
        onPointerDown={(e) => pick(e.clientX)}
        onPointerLeave={() => setHover(null)}
        onBlur={() => setHover(null)}
        onKeyDown={(e) => {
          if (e.key === "ArrowLeft") setHover((h) => Math.max(0, (h ?? values.length) - 1));
          if (e.key === "ArrowRight") setHover((h) => Math.min(values.length - 1, (h ?? -1) + 1));
        }}
      >
        <line x1="0" x2={W} y1={H - 0.5} y2={H - 0.5} stroke="var(--rule-strong)" strokeWidth="1" vectorEffect="non-scaling-stroke" />
        <path d={area} fill="var(--accent)" opacity="0.1" />
        <path d={line} fill="none" stroke="var(--accent)" strokeWidth="2" strokeLinejoin="round" vectorEffect="non-scaling-stroke" />
        {hover !== null && (
          <line x1={x(hover)} x2={x(hover)} y1="0" y2={H} stroke="var(--ink-3)" strokeWidth="1" vectorEffect="non-scaling-stroke" />
        )}
      </svg>
        {hover !== null && (
          <span
            aria-hidden
            className="pointer-events-none absolute size-2.5 -translate-x-1/2 -translate-y-1/2 rounded-full border-2 border-bg bg-accent"
            style={{ left: `${(hover / (values.length - 1)) * 100}%`, top: `${(y(values[hover]) / H) * 100}%` }}
          />
        )}
      </div>
      <div className="t-meta mt-1 flex justify-between" aria-hidden>
        <span>{dayLabel(0)}</span>
        <span>{dayLabel(values.length - 1)}</span>
      </div>
      <table className="sr-only">
        <caption>{label}</caption>
        <thead><tr><th>Day</th><th>Readers</th></tr></thead>
        <tbody>
          {values.map((v, i) => <tr key={i}><td>{dayLabel(i)}</td><td>{v}</td></tr>)}
        </tbody>
      </table>
    </figure>
  );
}
