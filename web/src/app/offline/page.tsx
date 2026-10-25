import type { Metadata } from "next";
import Link from "next/link";
import { IconOffline } from "@/components/icons";

export const metadata: Metadata = { title: "Offline" };
export const dynamic = "force-static";

// Served by the service worker when you're offline and a page hasn't been saved on this device yet.
export default function OfflinePage() {
  return (
    <div className="page pb-nav flex min-h-[80dvh] flex-col items-center justify-center text-center">
      <IconOffline size={40} className="text-ink-3" />
      <h1 className="t-display-m mt-5">You’re offline</h1>
      <p className="t-body mt-2 max-w-sm text-ink-2">
        This page hasn’t been saved on this device yet. Pages you’ve already opened, and everything in Saved, are still available.
      </p>
      <div className="mt-6 flex gap-2">
        <Link href="/" className="press inline-flex h-11 items-center rounded-full bg-surface px-5 font-medium">Last brief</Link>
        <Link href="/saved" className="press inline-flex h-11 items-center rounded-full bg-surface px-5 font-medium">Saved</Link>
      </div>
    </div>
  );
}
