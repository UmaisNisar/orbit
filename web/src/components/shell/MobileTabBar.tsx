"use client";

import Link from "next/link";
import { usePathname } from "next/navigation";
import { useEffect, useState } from "react";
import { tick } from "@/lib/client-store";
import { activeSection, SECTIONS, TODAY } from "./nav";

/** Tapping the tab you're already on scrolls back to the top, as in native apps. */
function onTab(active: boolean) {
  tick();
  if (active) window.scrollTo({ top: 0, behavior: matchMedia("(prefers-reduced-motion: reduce)").matches ? "instant" : "smooth" });
}

/**
 * Tucks the bar in once the page has moved down a little way and opens it again on the
 * way back up, near the top, on a new page, or when focus enters it. Small wobbles are
 * ignored, and so is movement the reader didn't make: mobile browsers resize the viewport
 * as their toolbars come and go, and Safari nudges the page when its toolbar returns at
 * the end of a page.
 */
function useCompactOnScroll(path: string) {
  const [on, setOn] = useState(false);
  const [seen, setSeen] = useState(path);
  if (seen !== path) {
    setSeen(path);
    setOn(false);
  }
  useEffect(() => {
    let last = window.scrollY;
    let lastHeight = window.innerHeight;
    let travel = 0;
    let frame = 0;
    const check = () => {
      frame = 0;
      const max = document.documentElement.scrollHeight - window.innerHeight;
      const y = Math.min(Math.max(window.scrollY, 0), Math.max(max, 0));
      const d = y - last;
      last = y;
      if (y < 48) {
        travel = 0;
        setOn(false);
        return;
      }
      if (window.innerHeight !== lastHeight || (y >= max - 4 && d <= 0)) {
        lastHeight = window.innerHeight;
        travel = 0;
        return;
      }
      travel = Math.sign(d) === Math.sign(travel) ? travel + d : d;
      if (travel > 28) setOn(true);
      else if (travel < -18) setOn(false);
    };
    const onScroll = () => {
      if (!frame) frame = requestAnimationFrame(check);
    };
    window.addEventListener("scroll", onScroll, { passive: true });
    return () => {
      cancelAnimationFrame(frame);
      window.removeEventListener("scroll", onScroll);
    };
  }, []);
  return { on, open: () => setOn(false) };
}

/**
 * The phone's primary navigation: Today as its own round button (the brief is home,
 * not a category), and the sections in a floating capsule. A lens slides to the
 * selected section. While you read, the bar narrows to icons only; it opens again when
 * you scroll back up. It hides while the keyboard is up so it never floats over a text
 * field on Android, and it reserves its own space via --nav-clear.
 */
export function MobileTabBar() {
  const pathname = usePathname();
  const active = activeSection(pathname);
  const index = SECTIONS.findIndex((s) => s.key === active);
  const [typing, setTyping] = useState(false);
  const compact = useCompactOnScroll(pathname);

  useEffect(() => {
    const isField = (el: EventTarget | null) =>
      el instanceof HTMLElement && (el.tagName === "INPUT" || el.tagName === "TEXTAREA" || el.isContentEditable) &&
      !(el instanceof HTMLInputElement && ["checkbox", "radio", "range", "button"].includes(el.type));
    const onIn = (e: FocusEvent) => isField(e.target) && setTyping(true);
    const onOut = () => setTimeout(() => setTyping(isField(document.activeElement)), 50);
    document.addEventListener("focusin", onIn);
    document.addEventListener("focusout", onOut);
    return () => {
      document.removeEventListener("focusin", onIn);
      document.removeEventListener("focusout", onOut);
    };
  }, []);

  const todayOn = active === "today";
  const inScreenRoom = active === "movies" || active === "tv";
  const n = SECTIONS.length;

  return (
    <nav
      aria-label="Sections"
      data-compact={compact.on}
      onFocus={compact.open}
      className={`tabbar ${inScreenRoom ? "screen-tokens" : ""} fixed inset-x-0 bottom-0 z-50 flex items-end justify-center gap-2.5 px-4 pb-[max(12px,env(safe-area-inset-bottom))] text-ink transition-[transform,opacity] duration-300 lg:hidden ${
        typing ? "pointer-events-none translate-y-6 opacity-0" : ""
      }`}
    >
      <Link
        href={TODAY.href}
        onClick={() => onTab(todayOn)}
        aria-current={todayOn ? "page" : undefined}
        aria-label="Today's brief"
        className={`tabbar-today glass press grid shrink-0 place-items-center rounded-full transition-colors ${todayOn ? "text-accent" : "text-ink-2"}`}
      >
        <span className={`tabbar-today-inner grid place-items-center rounded-full transition-colors duration-300 ${todayOn ? "bg-accent-soft" : ""}`}>
          <TODAY.Icon size={26} className={`transition-transform duration-500 ${todayOn ? "rotate-[24deg]" : ""}`} />
        </span>
      </Link>

      <ul className="tabbar-capsule glass relative grid w-full rounded-full p-[5px]" style={{ gridTemplateColumns: `repeat(${n}, minmax(0, 1fr))` }}>
        <span
          aria-hidden
          className="absolute inset-y-[5px] left-[5px] rounded-full bg-accent-soft transition-[transform,opacity] duration-500 ease-[var(--ease-spring)]"
          style={{ width: `calc((100% - 10px) / ${n})`, transform: `translateX(${Math.max(index, 0) * 100}%)`, opacity: index < 0 ? 0 : 1 }}
        />
        {SECTIONS.map((s, i) => {
          const on = i === index;
          return (
            <li key={s.key} className="relative">
              <Link
                href={s.href}
                onClick={() => onTab(on && pathname === s.href)}
                aria-current={on ? "page" : undefined}
                aria-label={s.label}
                className={`tabbar-tab press flex h-full flex-col items-center justify-center rounded-full transition-colors ${on ? "text-accent" : "text-ink-2"}`}
              >
                <s.Icon size={22} />
                <span aria-hidden className="tabbar-label text-[0.66rem] font-semibold tracking-[0.02em]">{s.label}</span>
              </Link>
            </li>
          );
        })}
      </ul>
    </nav>
  );
}
