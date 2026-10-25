"use client";

import { useRouter } from "next/navigation";
import { useState, useTransition } from "react";
import { IconRefresh } from "@/components/icons";
import { tick, toast } from "@/lib/client-store";

export function RefreshButton({ className = "" }: { className?: string }) {
  const router = useRouter();
  const [busy, setBusy] = useState(false);
  const [pending, start] = useTransition();
  const spinning = busy || pending;

  return (
    <button
      type="button"
      disabled={spinning}
      onClick={async () => {
        tick();
        setBusy(true);
        try {
          const res = await fetch("/api/refresh", { method: "POST" });
          if (!res.ok) throw new Error();
          start(() => router.refresh());
          toast("Brief refreshed");
        } catch {
          toast(navigator.onLine ? "Couldn’t refresh right now" : "You’re offline");
        } finally {
          setBusy(false);
        }
      }}
      className={`press inline-flex h-9 items-center gap-1.5 rounded-full px-3 text-[0.84rem] font-medium text-accent hover:bg-accent-soft disabled:opacity-70 ${className}`}
      aria-label="Refresh the brief"
    >
      <IconRefresh size={17} className={spinning ? "animate-spin [animation-duration:900ms]" : ""} />
      <span>{spinning ? "Refreshing" : "Refresh"}</span>
    </button>
  );
}
