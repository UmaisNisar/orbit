"use client";

import Link from "next/link";
import { usePathname, useRouter } from "next/navigation";
import { useEffect, useState } from "react";
import { IconBookmark, IconSearch, IconSettings, OrbitMark } from "@/components/icons";
import { activeSection, SECTIONS, TODAY } from "./nav";
import { ThemeToggle } from "./ThemeToggle";

/**
 * Desktop masthead. Sits flush with the page until you scroll, then becomes a quiet
 * translucent bar. Its height never changes, so nothing below it moves.
 */
export function DesktopNav() {
  const pathname = usePathname();
  const router = useRouter();
  const active = activeSection(pathname);
  const [scrolled, setScrolled] = useState(false);

  useEffect(() => {
    const onScroll = () => setScrolled(window.scrollY > 8);
    onScroll();
    window.addEventListener("scroll", onScroll, { passive: true });
    return () => window.removeEventListener("scroll", onScroll);
  }, []);

  useEffect(() => {
    // "/" or ⌘K opens search from anywhere, as in most reading apps.
    const onKey = (e: KeyboardEvent) => {
      const target = e.target as HTMLElement | null;
      const typing = target && (target.tagName === "INPUT" || target.tagName === "TEXTAREA" || target.isContentEditable);
      if ((e.key === "k" && (e.metaKey || e.ctrlKey)) || (e.key === "/" && !typing)) {
        e.preventDefault();
        if (window.location.pathname === "/search") document.getElementById("search-input")?.focus();
        else router.push("/search");
      }
    };
    window.addEventListener("keydown", onKey);
    return () => window.removeEventListener("keydown", onKey);
  }, [router]);

  const items = [TODAY, ...SECTIONS];
  return (
    <header
      className={`${active === "movies" || active === "tv" ? "screen-tokens" : ""} sticky top-0 z-40 hidden text-ink h-[var(--masthead-h)] lg:block transition-[background-color,box-shadow] duration-300 ${
        scrolled ? "bg-[color-mix(in_srgb,var(--bg)_82%,transparent)] shadow-[0_1px_0_var(--rule)] backdrop-blur-xl backdrop-saturate-150" : "bg-bg"
      }`}
    >
      <div className="page grid h-full grid-cols-[1fr_auto_1fr] items-center">
        <Link href="/" className="press group flex w-fit items-center gap-2.5" aria-label="ORBIT — Today">
          <OrbitMark size={26} className="text-ink transition-transform duration-700 group-hover:rotate-[24deg]" />
          <span className="font-display text-[1.32rem] font-medium tracking-[0.18em]">ORBIT</span>
        </Link>

        <nav aria-label="Sections">
          <ul className="flex items-center gap-1">
            {items.map((item) => {
              const on = active === item.key;
              return (
                <li key={item.key}>
                  <Link
                    href={item.href}
                    aria-current={on ? "page" : undefined}
                    className={`relative block rounded-full px-4 py-2 text-[0.92rem] font-medium transition-colors ${
                      on ? "text-ink" : "text-ink-2 hover:text-ink"
                    }`}
                  >
                    {item.label}
                    <span
                      aria-hidden
                      className={`absolute inset-x-4 -bottom-[1px] h-[2px] rounded-full bg-ink transition-[opacity,transform] duration-300 ${
                        on ? "opacity-100 scale-x-100" : "opacity-0 scale-x-50"
                      }`}
                    />
                  </Link>
                </li>
              );
            })}
          </ul>
        </nav>

        <div className="flex items-center justify-end gap-1">
          <Link
            href="/search"
            className="press mr-2 flex h-9 items-center gap-2 rounded-full bg-surface px-3.5 text-[0.85rem] text-ink-3 transition-colors hover:text-ink-2"
            aria-label="Search ORBIT"
          >
            <IconSearch size={17} />
            <span>Search</span>
            <kbd className="ml-3 rounded border border-rule px-1.5 font-sans text-[0.7rem] text-ink-3">/</kbd>
          </Link>
          <Link href="/saved" aria-label="Saved" className={`press grid size-10 place-items-center rounded-full hover:bg-surface ${pathname === "/saved" ? "text-accent" : "text-ink-2"}`}>
            <IconBookmark size={20} />
          </Link>
          <ThemeToggle />
          <Link href="/settings" aria-label="Settings" className={`press grid size-10 place-items-center rounded-full hover:bg-surface ${pathname === "/settings" ? "text-accent" : "text-ink-2"}`}>
            <IconSettings size={20} />
          </Link>
        </div>
      </div>
    </header>
  );
}
