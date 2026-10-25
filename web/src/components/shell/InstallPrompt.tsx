"use client";

import { useEffect, useState, useSyncExternalStore } from "react";
import { IconPlus, IconShare, OrbitMark } from "@/components/icons";

type BIPEvent = Event & { prompt: () => Promise<void>; userChoice: Promise<{ outcome: "accepted" | "dismissed" }> };

let deferred: BIPEvent | null = null;
const listeners = new Set<() => void>();
if (typeof window !== "undefined") {
  window.addEventListener("beforeinstallprompt", (e) => {
    e.preventDefault();
    deferred = e as BIPEvent;
    listeners.forEach((l) => l());
  });
  window.addEventListener("appinstalled", () => {
    deferred = null;
    listeners.forEach((l) => l());
  });
}

function useInstallState() {
  const canPrompt = useSyncExternalStore(
    (cb) => {
      listeners.add(cb);
      return () => listeners.delete(cb);
    },
    () => deferred !== null,
    () => false,
  );
  const [env, setEnv] = useState<{ standalone: boolean; ios: boolean }>({ standalone: true, ios: false });
  useEffect(() => {
    const standalone = matchMedia("(display-mode: standalone)").matches || (navigator as Navigator & { standalone?: boolean }).standalone === true;
    const ios = /iphone|ipad|ipod/i.test(navigator.userAgent) || (navigator.platform === "MacIntel" && navigator.maxTouchPoints > 1);
    // Reading platform details is only possible after mount.
    // eslint-disable-next-line react-hooks/set-state-in-effect
    setEnv({ standalone, ios });
  }, []);
  return { canPrompt, ...env };
}

/**
 * Installation, honestly per platform: Chromium browsers get the real install prompt;
 * iOS gets the actual Share → Add to Home Screen steps (Safari has no prompt API);
 * everything else, and an already-installed app, shows nothing.
 */
export function InstallRow() {
  const { canPrompt, standalone, ios } = useInstallState();
  if (standalone) return null;

  if (canPrompt) {
    return (
      <button
        type="button"
        onClick={async () => {
          if (!deferred) return;
          await deferred.prompt();
          await deferred.userChoice;
          deferred = null;
          listeners.forEach((l) => l());
        }}
        className="press flex w-full items-center gap-3.5 rounded-2xl bg-surface px-4 py-3.5 text-left"
      >
        <OrbitMark size={26} gap="var(--surface)" className="text-accent" />
        <span className="flex-1">
          <span className="block font-medium">Install ORBIT</span>
          <span className="t-meta">Opens in its own window, works offline with your last brief.</span>
        </span>
      </button>
    );
  }

  if (ios) {
    return (
      <div className="flex items-start gap-3.5 rounded-2xl bg-surface px-4 py-3.5">
        <OrbitMark size={26} gap="var(--surface)" className="mt-0.5 shrink-0 text-accent" />
        <p className="text-[0.9rem] leading-snug text-ink-2">
          <span className="block font-medium text-ink">Add ORBIT to your Home Screen</span>
          In Safari, tap <IconShare size={16} className="inline align-[-3px]" /> Share, then <IconPlus size={16} className="inline align-[-3px]" /> Add to Home Screen.
        </p>
      </div>
    );
  }
  return null;
}
