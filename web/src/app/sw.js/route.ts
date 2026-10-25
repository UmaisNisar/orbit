// The service worker, stamped with the deployment so each release replaces the last.
// Served from a route (not /public) so the version changes without editing a file.

export const dynamic = "force-static";

const VERSION = process.env.VERCEL_DEPLOYMENT_ID ?? process.env.VERCEL_GIT_COMMIT_SHA ?? `dev-${Date.now()}`;

const sw = String.raw`
const VERSION = ${JSON.stringify(VERSION)};
const PAGES = "orbit-pages-" + VERSION;
const STATIC = "orbit-static-" + VERSION;
const IMAGES = "orbit-images-v1";
const PRECACHE = ["/offline", "/manifest.webmanifest", "/icons/icon-192.png", "/icons/icon.svg"];
const MAX_PAGES = 40;
const MAX_IMAGES = 160;
const NETWORK_TIMEOUT = 7000;

self.addEventListener("install", (event) => {
  event.waitUntil(caches.open(STATIC).then((c) => c.addAll(PRECACHE)).then(() => self.skipWaiting()));
});

self.addEventListener("activate", (event) => {
  event.waitUntil(
    caches.keys().then((keys) => Promise.all(
      keys.filter((k) => (k.startsWith("orbit-pages-") && k !== PAGES) || (k.startsWith("orbit-static-") && k !== STATIC)).map((k) => caches.delete(k)),
    )).then(() => self.clients.claim()),
  );
});

async function trim(name, max) {
  const cache = await caches.open(name);
  const keys = await cache.keys();
  for (let i = 0; i < keys.length - max; i++) await cache.delete(keys[i]);
}

function timeout(ms) {
  return new Promise((_, reject) => setTimeout(() => reject(new Error("timeout")), ms));
}

// Pages: always try the network first so news is never stale while online. A copy is
// kept so the last brief opens offline; the page itself says when that copy is from.
async function page(request) {
  const cache = await caches.open(PAGES);
  try {
    const response = await Promise.race([fetch(request), timeout(NETWORK_TIMEOUT)]);
    if (response.ok && response.type === "basic") {
      cache.put(request, response.clone()).then(() => trim(PAGES, MAX_PAGES));
    }
    return response;
  } catch {
    const cached = await cache.match(request, { ignoreVary: true });
    if (cached) return cached;
    const url = new URL(request.url);
    if (url.search) {
      const bare = await cache.match(url.origin + url.pathname, { ignoreVary: true });
      if (bare) return bare;
    }
    return (await caches.match("/offline")) || new Response("Offline", { status: 503 });
  }
}

async function staticAsset(request) {
  const cached = await caches.match(request);
  if (cached) return cached;
  const response = await fetch(request);
  if (response.ok) (await caches.open(STATIC)).put(request, response.clone());
  return response;
}

// Images: cache-first with a bounded store (publisher and poster URLs change when content does).
async function image(request) {
  const cache = await caches.open(IMAGES);
  const cached = await cache.match(request);
  if (cached) return cached;
  try {
    const response = await fetch(request);
    if (response.ok || response.type === "opaque") cache.put(request, response.clone()).then(() => trim(IMAGES, MAX_IMAGES));
    return response;
  } catch {
    return new Response("", { status: 504 });
  }
}

self.addEventListener("fetch", (event) => {
  const { request } = event;
  if (request.method !== "GET") return;
  const url = new URL(request.url);

  if (request.mode === "navigate") {
    event.respondWith(page(request));
    return;
  }
  if (url.origin === self.location.origin) {
    if (url.pathname.startsWith("/_next/static/") || url.pathname.startsWith("/icons/")) {
      event.respondWith(staticAsset(request));
    }
    // RSC payloads and API calls go to the network; offline, Next falls back to a full
    // navigation, which the page handler above answers from the cache.
    return;
  }
  if (request.destination === "image") event.respondWith(image(request));
});
`;

export function GET() {
  return new Response(sw, {
    headers: {
      "Content-Type": "application/javascript; charset=utf-8",
      "Cache-Control": "no-cache, no-store, must-revalidate",
      "Service-Worker-Allowed": "/",
    },
  });
}
