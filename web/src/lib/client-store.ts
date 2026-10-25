"use client";

import { useSyncExternalStore } from "react";
import { PREFS_COOKIE, serializePrefs, THEME_COOKIE, type Prefs, type Theme } from "./prefs";
import type { StoryCard, TitleCard, TrendCard } from "./types";

// ── Cookies ────────────────────────────────────────────────────────────────

export function writeCookie(name: string, value: string) {
  document.cookie = `${name}=${value};path=/;max-age=31536000;samesite=lax`;
}

export function applyTheme(theme: Theme) {
  writeCookie(THEME_COOKIE, theme);
  const root = document.documentElement;
  root.setAttribute("data-theme-pref", theme);
  const resolved = theme === "system" ? (matchMedia("(prefers-color-scheme: dark)").matches ? "dark" : "light") : theme;
  const swap = () => root.setAttribute("data-theme", resolved);
  const doc = document as Document & { startViewTransition?: (cb: () => void) => void };
  if (doc.startViewTransition && !matchMedia("(prefers-reduced-motion: reduce)").matches) doc.startViewTransition(swap);
  else swap();
  themeListeners.forEach((l) => l());
}

const themeListeners = new Set<() => void>();
export function useThemePref(): Theme {
  return useSyncExternalStore(
    (cb) => {
      themeListeners.add(cb);
      return () => themeListeners.delete(cb);
    },
    () => (document.documentElement.getAttribute("data-theme-pref") as Theme) ?? "system",
    () => "system",
  );
}

export function savePrefs(p: Prefs) {
  writeCookie(PREFS_COOKIE, serializePrefs(p));
}

// ── Local collections (saved items, TV status, recent searches) ───────────

function safeRead<T>(key: string, fallback: T): T {
  try {
    const raw = localStorage.getItem(key);
    return raw ? (JSON.parse(raw) as T) : fallback;
  } catch {
    return fallback;
  }
}

function safeWrite(key: string, value: unknown) {
  try {
    localStorage.setItem(key, JSON.stringify(value));
  } catch {}
}

function createStore<T>(key: string, fallback: T) {
  let cache: T | undefined;
  const listeners = new Set<() => void>();
  const get = () => (cache ??= safeRead(key, fallback));
  const set = (next: T) => {
    cache = next;
    safeWrite(key, next);
    listeners.forEach((l) => l());
  };
  if (typeof window !== "undefined") {
    // Keep tabs in sync.
    window.addEventListener("storage", (e) => {
      if (e.key === key) {
        cache = undefined;
        listeners.forEach((l) => l());
      }
    });
  }
  const subscribe = (cb: () => void) => {
    listeners.add(cb);
    return () => listeners.delete(cb);
  };
  return { get, set, subscribe, fallback };
}

export type SavedItem =
  | { type: "story"; id: string; savedAt: string; story: StoryCard }
  | { type: "movie" | "tv"; id: string; savedAt: string; title: TitleCard }
  | { type: "trend"; id: string; savedAt: string; trend: TrendCard };

const savedStore = createStore<SavedItem[]>("orbit:saved:v1", []);
const emptySaved: SavedItem[] = [];

export function useSaved(): SavedItem[] {
  return useSyncExternalStore(savedStore.subscribe, savedStore.get, () => emptySaved);
}

export function isSaved(id: string) {
  return savedStore.get().some((s) => s.id === id);
}

export function toggleSaved(item: SavedItem): boolean {
  const list = savedStore.get();
  if (list.some((s) => s.id === item.id)) {
    savedStore.set(list.filter((s) => s.id !== item.id));
    return false;
  }
  savedStore.set([item, ...list].slice(0, 300));
  return true;
}

export function removeSaved(id: string) {
  savedStore.set(savedStore.get().filter((s) => s.id !== id));
}

export function clearSaved() {
  savedStore.set([]);
}

export type WatchStatus = "interested" | "watching" | "watched";
const watchStore = createStore<Record<string, WatchStatus>>("orbit:watch:v1", {});
const emptyWatch: Record<string, WatchStatus> = {};

export function useWatchStatus(): Record<string, WatchStatus> {
  return useSyncExternalStore(watchStore.subscribe, watchStore.get, () => emptyWatch);
}

export function setWatchStatus(id: string, status: WatchStatus | null) {
  const next = { ...watchStore.get() };
  if (status) next[id] = status;
  else delete next[id];
  watchStore.set(next);
}

const recentStore = createStore<string[]>("orbit:recent-searches:v1", []);
const emptyRecent: string[] = [];

export function useRecentSearches(): string[] {
  return useSyncExternalStore(recentStore.subscribe, recentStore.get, () => emptyRecent);
}

export function pushRecentSearch(q: string) {
  const t = q.trim();
  if (t.length < 2) return;
  recentStore.set([t, ...recentStore.get().filter((x) => x.toLowerCase() !== t.toLowerCase())].slice(0, 8));
}

export function clearRecentSearches() {
  recentStore.set([]);
}

// ── Toasts ────────────────────────────────────────────────────────────────

export type Toast = { id: number; message: string; action?: { label: string; href: string } };
let toastSeq = 0;
const toastListeners = new Set<(t: Toast) => void>();

export function toast(message: string, action?: Toast["action"]) {
  const t = { id: ++toastSeq, message, action };
  toastListeners.forEach((l) => l(t));
}

export function onToast(cb: (t: Toast) => void) {
  toastListeners.add(cb);
  return () => {
    toastListeners.delete(cb);
  };
}

// ── Haptics (Android Chrome only; iOS has no web vibration API) ───────────

export function tick() {
  try {
    if ("vibrate" in navigator && matchMedia("(pointer: coarse)").matches) navigator.vibrate(8);
  } catch {}
}
