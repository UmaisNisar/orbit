"use client";

import { usePathname, useRouter } from "next/navigation";
import { animate, motionValue } from "motion/react";
import { useEffect } from "react";
import { tick } from "@/lib/client-store";
import { SECTIONS, TODAY } from "./nav";

const ORDER: string[] = [TODAY.href, ...SECTIONS.map((s) => s.href)];

/**
 * How far a live swipe has dragged towards the next tab (−1…1), shared with the tab bar so
 * its lens travels with the finger. Only meaningful while swipeLive.on.
 */
export const swipe = motionValue(0);
export const swipeLive = { on: false };
const EDGE = 24;          // px from the screen edge reserved for the OS back/forward gesture
const DISTANCE = 70;      // px of travel to switch
const DOMINANCE = 1.8;    // horizontal travel must exceed vertical by this factor

/**
 * Swipe left or right on a tab's screen to move to the neighbouring tab, in tab-bar order.
 * Only on the top-level screens: detail pages keep the system's edge swipe for Back.
 * The page follows the finger with resistance, so the gesture is visible before it commits.
 */
export function SwipeTabs() {
  const pathname = usePathname();
  const router = useRouter();

  useEffect(() => {
    const index = ORDER.indexOf(pathname);
    if (index < 0 || !matchMedia("(pointer: coarse)").matches) return;
    const prev = ORDER[index - 1];
    const next = ORDER[index + 1];
    if (prev) router.prefetch(prev);
    if (next) router.prefetch(next);

    const main = document.getElementById("main");
    const reduced = matchMedia("(prefers-reduced-motion: reduce)").matches;
    let start: { x: number; y: number; t: number } | null = null;
    let horizontal: boolean | null = null;

    const blocked = (target: EventTarget | null) => {
      for (let el = target as HTMLElement | null; el && el !== document.body; el = el.parentElement) {
        if (el.matches("input, textarea, select, [contenteditable='true'], [data-no-swipe], [role='dialog']")) return true;
        if (el.scrollWidth > el.clientWidth + 4) {
          const ox = getComputedStyle(el).overflowX;
          if (ox === "auto" || ox === "scroll") return true;
        }
      }
      return false;
    };

    const reset = (smooth: boolean) => {
      // The lens glides back to its tab, then the bar takes it over again.
      if (swipeLive.on) animate(swipe, 0, { duration: reduced ? 0 : 0.26, ease: [0.22, 0.8, 0.24, 1] }).then(() => (swipeLive.on = false));
      if (!main) return;
      main.style.transition = smooth && !reduced ? "transform 260ms var(--ease-out-soft), opacity 260ms" : "";
      main.style.transform = "";
      main.style.opacity = "";
    };

    const onStart = (e: TouchEvent) => {
      if (e.touches.length !== 1) return;
      const t = e.touches[0];
      if (t.clientX < EDGE || t.clientX > window.innerWidth - EDGE || blocked(e.target)) return;
      start = { x: t.clientX, y: t.clientY, t: performance.now() };
      horizontal = null;
    };

    const onMove = (e: TouchEvent) => {
      if (!start || !main) return;
      const t = e.touches[0];
      const dx = t.clientX - start.x;
      const dy = t.clientY - start.y;
      if (horizontal === null && (Math.abs(dx) > 10 || Math.abs(dy) > 10)) horizontal = Math.abs(dx) > Math.abs(dy) * DOMINANCE;
      if (!horizontal) return;
      const target = dx < 0 ? next : prev;
      // Resistance: free-ish towards a neighbour, stiff where there's none.
      const shift = target ? dx * 0.35 : dx * 0.08;
      swipeLive.on = true;
      swipe.set(Math.max(-1, Math.min(1, (-dx / (window.innerWidth * 0.55)) * (target ? 1 : 0.15))));
      if (!reduced) {
        main.style.transition = "";
        main.style.transform = `translate3d(${shift}px,0,0)`;
        main.style.opacity = target ? String(1 - Math.min(Math.abs(dx) / 900, 0.25)) : "";
      }
    };

    const onEnd = (e: TouchEvent) => {
      if (!start) return;
      const t = e.changedTouches[0];
      const dx = t.clientX - start.x;
      const dy = t.clientY - start.y;
      const fast = performance.now() - start.t < 650;
      const target = dx < 0 ? next : prev;
      start = null;
      if (horizontal && target && Math.abs(dx) > DISTANCE && Math.abs(dx) > Math.abs(dy) * DOMINANCE && (fast || Math.abs(dx) > 140)) {
        tick();
        // Hand the lens to the tab bar where it is; it glides on to the new tab from there.
        swipeLive.on = false;
        swipe.jump(0);
        sessionStorage.setItem("orbit:swipe-in", dx < 0 ? "from-right" : "from-left");
        router.push(target);
        return;
      }
      reset(true);
    };

    window.addEventListener("touchstart", onStart, { passive: true });
    window.addEventListener("touchmove", onMove, { passive: true });
    window.addEventListener("touchend", onEnd, { passive: true });
    window.addEventListener("touchcancel", onEnd, { passive: true });
    return () => {
      window.removeEventListener("touchstart", onStart);
      window.removeEventListener("touchmove", onMove);
      window.removeEventListener("touchend", onEnd);
      window.removeEventListener("touchcancel", onEnd);
    };
  }, [pathname, router]);

  // The new screen slides in from the side the finger came from.
  useEffect(() => {
    const main = document.getElementById("main");
    const dir = sessionStorage.getItem("orbit:swipe-in");
    if (!main) return;
    main.style.transition = "";
    main.style.transform = "";
    main.style.opacity = "";
    if (!dir) return;
    sessionStorage.removeItem("orbit:swipe-in");
    if (matchMedia("(prefers-reduced-motion: reduce)").matches) return;
    main.animate(
      [
        { transform: `translate3d(${dir === "from-right" ? 36 : -36}px,0,0)`, opacity: 0.4 },
        { transform: "translate3d(0,0,0)", opacity: 1 },
      ],
      { duration: 280, easing: "cubic-bezier(0.22, 0.8, 0.24, 1)" },
    );
  }, [pathname]);

  return null;
}
