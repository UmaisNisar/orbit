"use client";

import { useRouter } from "next/navigation";
import { useState, useTransition } from "react";
import { IconCheck, IconMinus, IconPlus } from "@/components/icons";
import { InstallRow } from "@/components/shell/InstallPrompt";
import { applyTheme, clearRecentSearches, clearSaved, savePrefs, tick, toast, useThemePref } from "@/lib/client-store";
import { REGIONS, type Prefs, type Region, type Theme } from "@/lib/prefs";
import type { TopicInfo } from "@/lib/types";

type TopicState = "neutral" | "follow" | "mute";

export function SettingsForm({ initial, topics }: { initial: Prefs; topics: TopicInfo[] }) {
  const router = useRouter();
  const [prefs, setPrefs] = useState(initial);
  const [, start] = useTransition();
  const theme = useThemePref();

  const update = (next: Prefs, message = "Saved") => {
    tick();
    setPrefs(next);
    savePrefs(next);
    start(() => router.refresh());
    toast(message);
  };

  const stateOf = (key: string): TopicState => (prefs.interests.includes(key) ? "follow" : prefs.suppressed.includes(key) ? "mute" : "neutral");
  const cycle = (key: string) => {
    const s = stateOf(key);
    const interests = prefs.interests.filter((k) => k !== key);
    const suppressed = prefs.suppressed.filter((k) => k !== key);
    if (s === "neutral") interests.push(key);
    if (s === "follow") suppressed.push(key);
    update({ ...prefs, interests, suppressed }, s === "neutral" ? "Following" : s === "follow" ? "Showing less" : "Back to normal");
  };

  return (
    <div className="space-y-12">
      <Group title="Your interests" description="Followed topics rise a little in your brief; muted ones drop out. The day’s three most important stories always stay, whatever you mute, so you never miss something major.">
        {(["world", "tech"] as const).map((cat) => (
          <div key={cat} className="mt-5">
            <p className={`t-small mb-2.5 font-semibold ${cat === "world" ? "text-world" : "text-tech"}`}>{cat === "world" ? "World" : "Tech"}</p>
            <ul className="flex flex-wrap gap-2">
              {topics.filter((t) => t.category === cat).map((t) => {
                const s = stateOf(t.key);
                return (
                  <li key={t.key}>
                    <button
                      type="button"
                      onClick={() => cycle(t.key)}
                      aria-label={`${t.label}: ${s === "follow" ? "following" : s === "mute" ? "muted" : "normal"}. Tap to change.`}
                      className={`press inline-flex h-10 items-center gap-1.5 rounded-full px-4 text-[0.9rem] font-medium transition-colors ${
                        s === "follow" ? "bg-accent text-accent-ink" : s === "mute" ? "bg-surface text-ink-3 line-through decoration-1" : "bg-surface text-ink-2 hover:text-ink"
                      }`}
                    >
                      {s === "follow" ? <IconCheck size={16} /> : s === "mute" ? <IconMinus size={16} /> : <IconPlus size={16} className="opacity-60" />}
                      {t.label}
                    </button>
                  </li>
                );
              })}
            </ul>
          </div>
        ))}
        <p className="t-meta mt-4">Tap once to follow, again to mute, a third time to reset.</p>
      </Group>

      <Group title="Canada">
        <Toggle
          label="Prioritise Canadian news"
          detail="Canadian stories get a small boost, and the brief makes room for the day’s most important one."
          on={prefs.canada}
          onChange={(v) => update({ ...prefs, canada: v })}
        />
      </Group>

      <Group title="Internet culture">
        <Toggle
          label="Include Internet Culture in the brief"
          detail="Up to three of the week’s biggest memes and viral moments, after the news. The Culture tab is always there either way."
          on={prefs.culture}
          onChange={(v) => update({ ...prefs, culture: v })}
        />
      </Group>

      <Group title="Briefing">
        <Choice
          label="Default depth"
          value={prefs.depth}
          options={[{ value: "quick", label: "Quick · about 5 min" }, { value: "deep", label: "In depth · with context" }]}
          onChange={(v) => update({ ...prefs, depth: v as Prefs["depth"] })}
        />
      </Group>

      <Group title="Film & TV" description="Where-to-watch information is shown for this region when it has been verified.">
        <label className="flex items-center justify-between gap-4 rounded-2xl bg-surface px-4 py-3">
          <span className="font-medium">Region</span>
          <select
            value={prefs.region}
            onChange={(e) => update({ ...prefs, region: e.target.value as Region })}
            className="h-10 rounded-full bg-bg-elev px-4 text-[0.95rem] focus:outline-none focus-visible:shadow-[0_0_0_2px_var(--focus)]"
          >
            {REGIONS.map((r) => <option key={r.code} value={r.code}>{r.label}</option>)}
          </select>
        </label>
      </Group>

      <Group title="Appearance">
        <Choice
          label="Theme"
          value={theme}
          options={[{ value: "system", label: "Match system" }, { value: "light", label: "Light" }, { value: "dark", label: "Dark" }]}
          onChange={(v) => {
            tick();
            applyTheme(v as Theme);
          }}
        />
      </Group>

      <Group title="App">
        <InstallRow />
        <div className="mt-3 flex flex-wrap gap-2">
          <button
            type="button"
            onClick={() => {
              if (!confirm("Remove everything you’ve saved on this device?")) return;
              clearSaved();
              toast("Saved items cleared");
            }}
            className="press h-10 rounded-full bg-surface px-4 text-[0.9rem] font-medium text-signal"
          >
            Clear saved items
          </button>
          <button type="button" onClick={() => { clearRecentSearches(); toast("Search history cleared"); }} className="press h-10 rounded-full bg-surface px-4 text-[0.9rem] font-medium">
            Clear search history
          </button>
        </div>
      </Group>
    </div>
  );
}

function Group({ title, description, children }: { title: string; description?: string; children: React.ReactNode }) {
  return (
    <section>
      <h2 className="t-display-s border-t border-rule pt-5">{title}</h2>
      {description && <p className="t-small mt-1.5 max-w-xl text-ink-2">{description}</p>}
      <div className="mt-4">{children}</div>
    </section>
  );
}

function Toggle({ label, detail, on, onChange }: { label: string; detail?: string; on: boolean; onChange: (v: boolean) => void }) {
  return (
    <label className="flex cursor-pointer items-center justify-between gap-6 rounded-2xl bg-surface px-4 py-3.5">
      <span>
        <span className="block font-medium">{label}</span>
        {detail && <span className="t-meta mt-0.5 block">{detail}</span>}
      </span>
      <input type="checkbox" role="switch" checked={on} onChange={(e) => onChange(e.target.checked)} className="peer sr-only" />
      <span aria-hidden className={`relative h-[31px] w-[51px] shrink-0 rounded-full transition-colors duration-200 peer-focus-visible:shadow-[0_0_0_2px_var(--focus)] ${on ? "bg-accent" : "bg-surface-2 shadow-[inset_0_0_0_1px_var(--rule-strong)]"}`}>
        <span className={`absolute top-[2px] left-[2px] size-[27px] rounded-full bg-white shadow-[0_2px_6px_rgb(0_0_0/0.2)] transition-transform duration-300 ease-[var(--ease-spring)] ${on ? "translate-x-5" : ""}`} />
      </span>
    </label>
  );
}

function Choice<T extends string>({ label, value, options, onChange }: { label: string; value: T; options: { value: T; label: string }[]; onChange: (v: T) => void }) {
  return (
    <div role="radiogroup" aria-label={label} className="grid gap-1 rounded-2xl bg-surface p-1 sm:inline-grid sm:grid-flow-col">
      {options.map((o) => (
        <button
          key={o.value}
          type="button"
          role="radio"
          aria-checked={value === o.value}
          onClick={() => onChange(o.value)}
          className={`press flex h-11 items-center justify-between gap-3 rounded-xl px-4 text-left text-[0.92rem] font-medium transition-colors sm:justify-center ${
            value === o.value ? "bg-bg-elev text-ink shadow-[0_1px_2px_rgb(0_0_0/0.08),0_0_0_0.5px_var(--rule)]" : "text-ink-2"
          }`}
        >
          {o.label}
          {value === o.value && <IconCheck size={17} className="text-accent sm:hidden" />}
        </button>
      ))}
    </div>
  );
}
