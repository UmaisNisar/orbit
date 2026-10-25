"use client";

import { IconMoon, IconSun } from "@/components/icons";
import { applyTheme, useThemePref } from "@/lib/client-store";
import type { Theme } from "@/lib/prefs";

/** Desktop quick toggle: cycles light → dark → system. Full choice lives in Settings. */
export function ThemeToggle() {
  const pref = useThemePref();
  const next: Record<Theme, Theme> = { light: "dark", dark: "system", system: "light" };
  const label = { light: "Light theme", dark: "Dark theme", system: "Theme follows system" }[pref];
  return (
    <button
      type="button"
      onClick={() => applyTheme(next[pref])}
      className="press grid size-10 place-items-center rounded-full text-ink-2 hover:bg-surface"
      aria-label={`${label}. Switch to ${next[pref]}`}
      title={label}
    >
      <span className="relative block size-5">
        <IconSun size={20} className="absolute inset-0 transition-[opacity,transform] duration-300 [[data-theme=dark]_&]:scale-75 [[data-theme=dark]_&]:opacity-0" />
        <IconMoon size={20} className="absolute inset-0 scale-75 opacity-0 transition-[opacity,transform] duration-300 [[data-theme=dark]_&]:scale-100 [[data-theme=dark]_&]:opacity-100" />
      </span>
    </button>
  );
}
