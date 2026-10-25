"use client";

import Link from "next/link";
import { useState } from "react";
import { Drawer } from "vaul";
import { IconBookmark, IconChevron, IconInfo, IconSettings, IconUser, OrbitMark } from "@/components/icons";
import { applyTheme, tick, useSaved, useThemePref } from "@/lib/client-store";
import type { Theme } from "@/lib/prefs";
import { InstallRow } from "./InstallPrompt";

/**
 * Secondary navigation on phones: Saved, Settings, appearance and About, in a
 * draggable bottom sheet — reachable with one thumb, without crowding the tab bar.
 */
export function YouButton() {
  const [open, setOpen] = useState(false);
  const saved = useSaved();
  const theme = useThemePref();

  return (
    <Drawer.Root open={open} onOpenChange={setOpen}>
      <Drawer.Trigger asChild>
        <button type="button" onClick={tick} aria-label="You: saved, settings and appearance" className="press relative grid size-11 place-items-center rounded-full text-ink-2">
          <IconUser size={23} />
          {saved.length > 0 && <span aria-hidden className="absolute right-2 top-2 size-2 rounded-full bg-accent ring-2 ring-bg" />}
        </button>
      </Drawer.Trigger>
      <Drawer.Portal>
        <Drawer.Overlay className="fixed inset-0 z-[60] bg-[var(--scrim)]" />
        <Drawer.Content
          aria-describedby={undefined}
          className="fixed inset-x-0 bottom-0 z-[61] mx-auto flex h-[min(31rem,86dvh)] max-w-lg flex-col rounded-t-[28px] bg-bg-elev pb-[max(16px,env(safe-area-inset-bottom))] outline-none"
        >
          <div aria-hidden className="mx-auto mt-2.5 h-1.5 w-10 shrink-0 rounded-full bg-rule-strong" />
          <div className="flex items-center gap-3 px-6 pt-5 pb-4">
            <OrbitMark size={30} gap="var(--bg-elev)" className="text-accent" />
            <div>
              <Drawer.Title className="font-display text-[1.45rem] leading-tight">Your ORBIT</Drawer.Title>
              <p className="t-meta">Stored on this device. No account needed.</p>
            </div>
          </div>

          <div className="flex-1 overflow-y-auto overscroll-contain px-4">
            <ul className="overflow-hidden rounded-2xl bg-surface">
              <SheetLink href="/saved" onNavigate={() => setOpen(false)} icon={<IconBookmark size={21} />} label="Saved" detail={saved.length ? String(saved.length) : undefined} />
              <SheetLink href="/settings" onNavigate={() => setOpen(false)} icon={<IconSettings size={21} />} label="Settings & interests" />
              <SheetLink href="/about" onNavigate={() => setOpen(false)} icon={<IconInfo size={21} />} label="How ORBIT decides" />
            </ul>

            <p className="t-kicker mt-6 mb-2 px-2 text-ink-3">Appearance</p>
            <div role="radiogroup" aria-label="Theme" className="grid grid-cols-3 gap-1 rounded-2xl bg-surface p-1">
              {(["system", "light", "dark"] as Theme[]).map((t) => (
                <button
                  key={t}
                  type="button"
                  role="radio"
                  aria-checked={theme === t}
                  onClick={() => {
                    tick();
                    applyTheme(t);
                  }}
                  className={`press h-11 rounded-xl text-[0.9rem] font-medium capitalize transition-colors ${theme === t ? "bg-bg-elev text-ink shadow-[0_1px_2px_rgb(0_0_0/0.08),0_0_0_0.5px_var(--rule)]" : "text-ink-2"}`}
                >
                  {t === "system" ? "Auto" : t}
                </button>
              ))}
            </div>

            <div className="mt-4">
              <InstallRow />
            </div>
          </div>
        </Drawer.Content>
      </Drawer.Portal>
    </Drawer.Root>
  );
}

function SheetLink({ href, icon, label, detail, onNavigate }: { href: string; icon: React.ReactNode; label: string; detail?: string; onNavigate: () => void }) {
  return (
    <li className="border-b border-rule last:border-0">
      <Link href={href} onClick={onNavigate} className="press flex h-14 items-center gap-3.5 px-4 active:bg-surface-2">
        <span className="text-accent">{icon}</span>
        <span className="flex-1 text-[1rem] font-medium">{label}</span>
        {detail && <span className="t-meta">{detail}</span>}
        <IconChevron size={18} className="text-ink-3" />
      </Link>
    </li>
  );
}
