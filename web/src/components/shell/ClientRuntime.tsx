"use client";

import Link from "next/link";
import { usePathname } from "next/navigation";
import { useEffect, useRef, useState } from "react";
import { IconOffline } from "@/components/icons";
import { onToast, type Toast } from "@/lib/client-store";
import { activeSection } from "./nav";

/**
 * Everything that has to run once per app session: service worker registration,
 * in-app navigation depth (for native-style back), the Screening Room ground colour,
 * the offline notice and toasts.
 */
export function ClientRuntime() {
  const pathname = usePathname();
  const popped = useRef(false);

  useEffect(() => {
    const onPop = () => {
      popped.current = true;
    };
    window.addEventListener("popstate", onPop);
    return () => window.removeEventListener("popstate", onPop);
  }, []);

  useEffect(() => {
    // A new screen starts at the top. Next only scrolls when the new page's top is off-screen,
    // and the loading skeleton can change the page height mid-navigation, so it sometimes
    // landed halfway down. Back/forward keep their restored position.
    if (popped.current) {
      popped.current = false;
      return;
    }
    if (!window.location.hash) window.scrollTo({ top: 0, left: 0, behavior: "instant" });
  }, [pathname]);

  useEffect(() => {
    if ("serviceWorker" in navigator && process.env.NODE_ENV === "production") {
      navigator.serviceWorker.register("/sw.js", { scope: "/" }).catch(() => {});
    }
  }, []);

  useEffect(() => {
    // A small stack of in-app screens: returning to the previous entry is a "back".
    try {
      const stack = JSON.parse(sessionStorage.getItem("orbit:nav-stack") ?? "[]") as string[];
      if (stack.length >= 2 && stack[stack.length - 2] === pathname) stack.pop();
      else if (stack[stack.length - 1] !== pathname) stack.push(pathname);
      sessionStorage.setItem("orbit:nav-stack", JSON.stringify(stack.slice(-50)));
    } catch {}
    const section = activeSection(pathname);
    document.documentElement.dataset.room = section === "movies" || section === "tv" ? "screen" : "";
  }, [pathname]);

  return (
    <>
      <OfflineNotice />
      <Toaster />
    </>
  );
}

function OfflineNotice() {
  const [offline, setOffline] = useState(false);
  const [renderedAt, setRenderedAt] = useState<string | null>(null);

  useEffect(() => {
    const update = () => {
      setOffline(!navigator.onLine);
      setRenderedAt(document.querySelector<HTMLMetaElement>('meta[name="orbit-data-as-of"]')?.content ?? null);
    };
    update();
    window.addEventListener("online", update);
    window.addEventListener("offline", update);
    return () => {
      window.removeEventListener("online", update);
      window.removeEventListener("offline", update);
    };
  }, []);

  if (!offline) return null;
  const asOf = renderedAt
    ? new Intl.DateTimeFormat(undefined, { hour: "numeric", minute: "2-digit", month: "short", day: "numeric" }).format(new Date(renderedAt))
    : null;
  return (
    <div role="status" className="fixed inset-x-0 top-[calc(env(safe-area-inset-top)+var(--topbar-h)+8px)] z-[45] flex justify-center px-4 lg:top-[calc(var(--masthead-h)+10px)]">
      <div className="glass flex max-w-md items-center gap-2.5 rounded-full px-4 py-2 text-[0.84rem] text-ink-2">
        <IconOffline size={18} className="shrink-0 text-warn" />
        <span>
          You&rsquo;re offline.{asOf ? ` Showing the copy from ${asOf}; it may be out of date.` : " Showing what was saved on this device."}
        </span>
      </div>
    </div>
  );
}

function Toaster() {
  const [items, setItems] = useState<Toast[]>([]);
  useEffect(
    () =>
      onToast((t) => {
        setItems((list) => [...list.slice(-1), t]);
        setTimeout(() => setItems((list) => list.filter((x) => x.id !== t.id)), 2600);
      }),
    [],
  );
  return (
    <div aria-live="polite" className="pointer-events-none fixed inset-x-0 bottom-[calc(var(--nav-clear)+4px)] z-[70] flex flex-col items-center gap-2 px-4 lg:bottom-8">
      {items.map((t) => (
        <div key={t.id} className="glass rise pointer-events-auto flex items-center gap-4 rounded-full py-2.5 pr-2.5 pl-5 text-[0.9rem] font-medium">
          <span>{t.message}</span>
          {t.action ? (
            <Link href={t.action.href} className="rounded-full bg-accent-soft px-3 py-1 text-[0.82rem] text-accent">
              {t.action.label}
            </Link>
          ) : (
            <span className="w-1" />
          )}
        </div>
      ))}
    </div>
  );
}
