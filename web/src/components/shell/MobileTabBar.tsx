"use client";

import { animate, motion, useMotionValue, useReducedMotion, useTransform, useVelocity } from "motion/react";
import Link from "next/link";
import { usePathname, useRouter } from "next/navigation";
import { type CSSProperties, useEffect, useLayoutEffect, useRef, useState, useSyncExternalStore } from "react";
import { tick } from "@/lib/client-store";
import { canRefract, Refraction, useElementSize, useSettled, useToneBeneath } from "./glass";
import { activeSection, SECTIONS, TODAY } from "./nav";
import { swipe, swipeLive } from "./SwipeTabs";

const noSubscribe = () => () => {};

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
 * not a category), and the sections in a floating capsule of liquid glass. A lens sits
 * under the section you're on and slides to the next on a spring, stretching with its
 * speed. Press the capsule and the lens lifts into a clear drop under your finger; drag
 * along it and it follows, ticking at each section, and lets go onto the one you release
 * on, as on iOS. A swipe across the page carries the lens along too.
 *
 * The glass goes dark over photographs and light over the page. While you read, the bar
 * narrows to icons only; it opens again when you scroll back up. It steps below the
 * screen while the keyboard is up so it never floats over a text field on Android, and
 * it reserves its own space via --nav-clear.
 */
export function MobileTabBar() {
  const pathname = usePathname();
  const router = useRouter();
  const active = activeSection(pathname);
  const index = SECTIONS.findIndex((s) => s.key === active);
  const [typing, setTyping] = useState(false);
  const compact = useCompactOnScroll(pathname);
  const reduced = useReducedMotion() ?? false;
  // Server and first paint use plain blur; Chromium switches to refraction once hydrated.
  const refract = useSyncExternalStore(noSubscribe, canRefract, () => false);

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

  const capsule = useRef<HTMLDivElement>(null);
  const today = useRef<HTMLAnchorElement>(null);
  const track = useRef<HTMLUListElement>(null);
  const tone = useToneBeneath(capsule, !typing);
  // The refraction maps follow each pane's size once it has settled, not every frame of a resize.
  const glass = useSettled(useElementSize(capsule));
  const disc = useSettled(useElementSize(today));
  const [slot, setSlot] = useState(0);
  const lensW = useSettled(slot);
  useLayoutEffect(() => {
    const el = track.current;
    if (!el) return;
    const measure = () => setSlot(el.clientWidth / n);
    measure();
    const ro = new ResizeObserver(measure);
    ro.observe(el);
    return () => ro.disconnect();
  }, [n]);

  // The lens moves on a spring; its speed stretches it sideways and thins it a touch, and a
  // press lifts it (a little wider, taller than the bar) until the finger lets go.
  const x = useMotionValue(0);
  const lift = useMotionValue(0);
  const speed = useVelocity(x);
  const stretch = useTransform(speed, [-2600, 0, 2600], [0.2, 0, 0.2]);
  const scaleX = useTransform(() => 1 + (reduced ? 0 : stretch.get()) + lift.get() * 0.14);
  const scaleY = useTransform(() => 1 - (reduced ? 0 : stretch.get() / 2) + lift.get() * 0.24);
  const glide = { type: "spring", stiffness: 520, damping: 38, mass: 0.9 } as const;
  const placed = useRef({ slot: 0, index: -1 });
  useLayoutEffect(() => {
    if (!slot || index < 0) return;
    const last = placed.current;
    placed.current = { slot, index };
    // First paint, coming from Today, the bar narrowing, or no motion wanted: just be there.
    if (last.index < 0 || last.slot !== slot || reduced) {
      x.jump(index * slot);
      return;
    }
    if (last.index === index) return;
    const run = animate(x, index * slot, glide);
    return () => run.stop();
    // eslint-disable-next-line react-hooks/exhaustive-deps
  }, [index, slot, reduced, x]);

  useEffect(
    () =>
      swipe.on("change", (v) => {
        if (swipeLive.on && slot && index >= 0) x.set(Math.min(Math.max((index + v) * slot, 0), (n - 1) * slot));
      }),
    [index, slot, n, x],
  );

  // Press and drag. A tap is left to the link (so keyboards and screen readers work the same);
  // once the finger travels, the capsule captures it and navigates on release.
  const [hover, setHover] = useState<number | null>(null);
  const press = useRef<{ id: number; x0: number; dragging: boolean; at: number } | null>(null);
  const swallowClick = useRef(false);
  const centreAt = (clientX: number) => {
    const r = track.current!.getBoundingClientRect();
    return Math.min(Math.max(clientX - r.left - slot / 2, 0), slot * (n - 1));
  };
  const settle = (to: number) => {
    animate(lift, 0, reduced ? { duration: 0 } : { type: "spring", stiffness: 420, damping: 32 });
    if (to >= 0) animate(x, to * slot, reduced ? { duration: 0 } : glide);
    setHover(null);
  };

  return (
    <nav
      aria-label="Sections"
      data-compact={compact.on}
      data-lifted={hover !== null}
      data-no-swipe
      onFocus={compact.open}
      aria-hidden={typing || undefined}
      inert={typing || undefined}
      // Panes hide by moving, never by fading: opacity would flatten the blur behind them.
      className={`tabbar ${inScreenRoom ? "screen-tokens" : ""} fixed inset-x-0 bottom-0 z-50 flex items-end justify-center gap-2.5 px-4 pb-[max(12px,env(safe-area-inset-bottom))] transition-[transform,visibility] duration-300 lg:hidden ${
        typing ? "invisible translate-y-[calc(100%+24px)]" : ""
      }`}
    >
      {refract && (
        <>
          <Refraction id="orbit-tab-glass" w={glass.w} h={glass.h} bezel={18} depth={12} blur={6} />
          <Refraction id="orbit-today-glass" w={disc.w} h={disc.h} bezel={16} depth={10} blur={6} />
          <Refraction id="orbit-lens-glass" w={lensW} h={glass.h - 10} bezel={12} depth={3} zoom={1.18} blur={0} saturate={1.2} />
        </>
      )}

      <Link
        ref={today}
        href={TODAY.href}
        onClick={() => onTab(todayOn)}
        aria-current={todayOn ? "page" : undefined}
        aria-label="Today's brief"
        data-tone={tone}
        data-on={todayOn}
        draggable={false}
        style={refract ? ({ "--g-filter": "url(#orbit-today-glass)" } as CSSProperties) : undefined}
        className="tabbar-today liquid press relative grid shrink-0 place-items-center rounded-full"
      >
        <span className="tabbar-today-inner grid place-items-center rounded-full">
          <TODAY.Icon size={26} className={`transition-transform duration-500 ${todayOn ? "rotate-[24deg]" : ""}`} />
        </span>
      </Link>

      <div
        ref={capsule}
        data-tone={tone}
        style={refract ? ({ "--g-filter": "url(#orbit-tab-glass)", "--lens-filter": "url(#orbit-lens-glass)" } as CSSProperties) : undefined}
        className="tabbar-capsule liquid relative w-full rounded-full"
        onPointerDown={(e) => {
          if (e.button !== 0 || !slot || typing) return;
          const c = centreAt(e.clientX);
          press.current = { id: e.pointerId, x0: e.clientX, dragging: false, at: Math.round(c / slot) };
          // From Today there's no lens yet: it forms under the finger rather than sliding in.
          if (index < 0) x.jump(c);
          animate(lift, 1, reduced ? { duration: 0 } : { type: "spring", stiffness: 520, damping: 30 });
          animate(x, c, reduced ? { duration: 0 } : { type: "spring", stiffness: 700, damping: 44 });
          setHover(Math.round(c / slot));
        }}
        onPointerMove={(e) => {
          const p = press.current;
          if (!p || p.id !== e.pointerId) return;
          if (!p.dragging) {
            if (Math.abs(e.clientX - p.x0) < 8) return;
            p.dragging = true;
            x.stop();
            capsule.current?.setPointerCapture?.(e.pointerId);
          }
          const c = centreAt(e.clientX);
          x.set(c);
          const at = Math.round(c / slot);
          if (at !== p.at) {
            p.at = at;
            tick();
            setHover(at);
          }
        }}
        onPointerUp={(e) => {
          const p = press.current;
          if (!p || p.id !== e.pointerId) return;
          press.current = null;
          settle(p.at);
          if (p.dragging) {
            // The click that follows a drag isn't a tap on whatever ended up under the finger.
            swallowClick.current = true;
            window.setTimeout(() => (swallowClick.current = false), 60);
            if (p.at !== index) router.push(SECTIONS[p.at].href);
            else onTab(pathname === SECTIONS[p.at].href);
          }
        }}
        onPointerCancel={() => {
          press.current = null;
          settle(index);
        }}
        onClickCapture={(e) => {
          if (swallowClick.current) {
            e.preventDefault();
            e.stopPropagation();
            swallowClick.current = false;
          }
        }}
      >
        <div aria-hidden className="tabbar-lens-track absolute inset-y-0 right-[5px] left-[5px]">
          <motion.span
            className="tabbar-lens"
            data-lifted={hover !== null}
            style={{ width: slot, x, scaleX, scaleY, opacity: (hover !== null || index >= 0) && slot ? 1 : 0 }}
          />
        </div>
        <ul ref={track} className="absolute inset-y-0 right-[5px] left-[5px] z-[1] grid" style={{ gridTemplateColumns: `repeat(${n}, minmax(0, 1fr))` }}>
          {SECTIONS.map((s, i) => (
            <li key={s.key} className="relative">
              <Link
                href={s.href}
                onClick={() => onTab(i === index && pathname === s.href)}
                aria-current={i === index ? "page" : undefined}
                aria-label={s.label}
                draggable={false}
                data-on={hover !== null ? i === hover : i === index}
                className="tabbar-tab flex h-full flex-col items-center justify-center rounded-full"
              >
                <span className="tabbar-icon"><s.Icon size={22} /></span>
                <span aria-hidden className="tabbar-label text-[0.66rem] font-semibold tracking-[0.02em]">{s.label}</span>
              </Link>
            </li>
          ))}
        </ul>
      </div>
    </nav>
  );
}
