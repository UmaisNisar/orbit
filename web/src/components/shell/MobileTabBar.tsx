"use client";

import Link from "next/link";
import { usePathname } from "next/navigation";
import { useEffect, useState } from "react";
import { tick } from "@/lib/client-store";

/** Tapping the tab you're already on scrolls back to the top, as in native apps. */
function onTab(active: boolean) {
  tick();
  if (active) window.scrollTo({ top: 0, behavior: matchMedia("(prefers-reduced-motion: reduce)").matches ? "instant" : "smooth" });
}
import { activeSection, SECTIONS, TODAY } from "./nav";

/**
 * The phone's primary navigation: Today as its own round button (the brief is home,
 * not a fifth category), and the four sections in a floating capsule. A lens slides
 * to the selected section. It hides while the keyboard is up so it never floats
 * over a text field on Android, and it reserves its own space via --nav-clear.
 */
export function MobileTabBar() {
  const pathname = usePathname();
  const active = activeSection(pathname);
  const index = SECTIONS.findIndex((s) => s.key === active);
  const [typing, setTyping] = useState(false);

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

  return (
    <nav
      aria-label="Sections"
      className={`${inScreenRoom ? "screen-tokens" : ""} fixed inset-x-0 text-ink bottom-0 z-50 flex justify-center gap-2.5 px-4 pb-[max(12px,env(safe-area-inset-bottom))] transition-[transform,opacity] duration-300 lg:hidden ${
        typing ? "pointer-events-none translate-y-6 opacity-0" : ""
      }`}
    >
      <Link
        href={TODAY.href}
        onClick={() => onTab(todayOn)}
        aria-current={todayOn ? "page" : undefined}
        aria-label="Today's brief"
        className={`glass press grid size-[var(--tabbar-h)] shrink-0 place-items-center rounded-full transition-colors ${todayOn ? "text-accent" : "text-ink-2"}`}
      >
        <span className={`grid size-[calc(var(--tabbar-h)-10px)] place-items-center rounded-full transition-colors duration-300 ${todayOn ? "bg-accent-soft" : ""}`}>
          <TODAY.Icon size={26} className={`transition-transform duration-500 ${todayOn ? "rotate-[24deg]" : ""}`} />
        </span>
      </Link>

      <ul className="glass relative grid h-[var(--tabbar-h)] w-full max-w-[22rem] grid-cols-4 rounded-full p-[5px]">
        <span
          aria-hidden
          className="absolute inset-y-[5px] left-[5px] w-[calc((100%-10px)/4)] rounded-full bg-accent-soft transition-[transform,opacity] duration-500 ease-[var(--ease-spring)]"
          style={{ transform: `translateX(${Math.max(index, 0) * 100}%)`, opacity: index < 0 ? 0 : 1 }}
        />
        {SECTIONS.map((s, i) => {
          const on = i === index;
          return (
            <li key={s.key} className="relative">
              <Link
                href={s.href}
                onClick={() => onTab(on && pathname === s.href)}
                aria-current={on ? "page" : undefined}
                className={`press flex h-full flex-col items-center justify-center gap-[3px] rounded-full transition-colors ${on ? "text-accent" : "text-ink-2"}`}
              >
                <s.Icon size={22} />
                <span className="text-[0.66rem] font-semibold tracking-[0.02em]">{s.label}</span>
              </Link>
            </li>
          );
        })}
      </ul>
    </nav>
  );
}
