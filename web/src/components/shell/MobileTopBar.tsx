"use client";

import Link from "next/link";
import { useRouter } from "next/navigation";
import { useEffect, useState, type ReactNode } from "react";
import { IconBack, IconSearch } from "@/components/icons";
import { YouButton } from "./YouSheet";

export function useScrolledPast(px: number) {
  const [past, setPast] = useState(false);
  useEffect(() => {
    const on = () => setPast(window.scrollY > px);
    on();
    window.addEventListener("scroll", on, { passive: true });
    return () => window.removeEventListener("scroll", on);
  }, [px]);
  return past;
}

/** Back that behaves like a native back button: pops in-app history, or goes to the parent screen on a cold open. */
export function useNativeBack(fallback: string) {
  const router = useRouter();
  return () => {
    let depth = 0;
    try {
      depth = (JSON.parse(sessionStorage.getItem("orbit:nav-stack") ?? "[]") as string[]).length;
    } catch {}
    if (depth > 1) router.back();
    else router.push(fallback);
  };
}

/**
 * The phone's top bar. Transparent over a page's large title, then a compact glass
 * bar with the small title once you've scrolled past it — the familiar native
 * pattern, with fixed height so the content never shifts.
 */
export function MobileTopBar({
  title,
  back,
  actions,
  alwaysTitle = false,
}: {
  title: string;
  back?: string;
  actions?: ReactNode;
  alwaysTitle?: boolean;
}) {
  const scrolled = useScrolledPast(alwaysTitle ? 4 : 52);
  const goBack = useNativeBack(back ?? "/");
  const showTitle = alwaysTitle ? scrolled || !!back : scrolled;

  return (
    <div className="lg:hidden">
      <div
        className={`fixed inset-x-0 top-0 z-40 pt-[env(safe-area-inset-top)] transition-[background-color,box-shadow,backdrop-filter] duration-300 ${
          scrolled ? "bg-[color-mix(in_srgb,var(--bg)_78%,transparent)] shadow-[0_0.5px_0_var(--rule-strong)] backdrop-blur-xl backdrop-saturate-150" : "bg-transparent"
        }`}
      >
        <div className="grid h-[var(--topbar-h)] grid-cols-[5.5rem_1fr_5.5rem] items-center px-2">
          <div className="flex items-center">
            {back ? (
              <button type="button" onClick={goBack} className="press -ml-0.5 flex h-11 items-center gap-0.5 rounded-full pr-3 pl-1.5 text-accent" aria-label="Back">
                <IconBack size={24} />
              </button>
            ) : (
              <Link href="/search" aria-label="Search" className="press grid size-11 place-items-center rounded-full text-ink-2">
                <IconSearch size={22} />
              </Link>
            )}
          </div>
          <div
            aria-hidden
            className={`truncate text-center text-[1rem] font-semibold transition-[opacity,transform] duration-300 ${showTitle ? "opacity-100" : "translate-y-1 opacity-0"}`}
          >
            {title}
          </div>
          <div className="flex items-center justify-end gap-0.5">
            {actions}
            {!back && <YouButton />}
          </div>
        </div>
      </div>
      <div aria-hidden className="h-[calc(var(--topbar-h)+env(safe-area-inset-top))]" />
    </div>
  );
}
