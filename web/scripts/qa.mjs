// Interaction QA for the core flows. Usage: node scripts/qa.mjs http://localhost:3100
// Uses Playwright's default headless Chromium only.
import { chromium } from "playwright";

const base = process.argv[2] ?? "http://localhost:3100";
const results = [];
const check = (name, ok, detail = "") => {
  results.push({ name, ok });
  console.log(`${ok ? "PASS" : "FAIL"}  ${name}${detail ? `  (${detail})` : ""}`);
};

const browser = await chromium.launch();
const ctx = await browser.newContext({ viewport: { width: 390, height: 844 }, isMobile: true, hasTouch: true, deviceScaleFactor: 2 });
const page = await ctx.newPage();
const errors = [];
page.on("pageerror", (e) => errors.push(e.message));

// 1. Home renders a lead story and the tab bar.
await page.goto(base + "/", { waitUntil: "networkidle" });
check("brief has a lead story", (await page.locator("section[aria-label='Lead story'] h2").count()) === 1);
check("tab bar present", await page.locator("nav[aria-label='Sections']:visible").getByText("World").isVisible());

// 2. Depth toggle switches to the in-depth brief.
await page.getByRole("link", { name: "In depth" }).first().click();
await page.waitForURL(/depth=deep/);
check("depth toggle", (await page.locator("text=With context").count()) > 0);

// 3. Open a story, save it, go back: scroll position restored.
await page.goto(base + "/world", { waitUntil: "networkidle" });
await page.evaluate(() => window.scrollTo(0, 1200));
await page.waitForTimeout(300);
const before = await page.evaluate(() => window.scrollY);
const link = page.locator("section[aria-label='Top stories'] h3 a").first();
const headline = (await link.textContent())?.trim();
await link.click();
await page.waitForURL(/\/world\/[a-z0-9]+$/);
await page.waitForLoadState("networkidle");
check("story page opens", (await page.locator("h1").textContent())?.trim().length > 10, headline?.slice(0, 50));
await page.getByRole("button", { name: "Save" }).first().click();
await page.waitForTimeout(300);
check("save gives feedback", (await page.locator("text=Saved").count()) > 0);
await page.getByRole("button", { name: "Back" }).click();
await page.waitForURL(/\/world$/);
await page.waitForTimeout(700);
const after = await page.evaluate(() => window.scrollY);
check("scroll restored on back", Math.abs(after - before) < 120, `${before} → ${after}`);

// 3b. Switching tabs from a scrolled page starts the new screen at the top; the page ends with padding.
await page.goto(base + "/world", { waitUntil: "networkidle" });
await page.evaluate(() => window.scrollTo(0, 1500));
await page.waitForTimeout(300);
await page.locator("nav[aria-label='Sections']:visible").getByRole("link", { name: "Tech", exact: true }).click();
await page.waitForURL(/\/tech$/);
await page.waitForLoadState("networkidle");
await page.waitForTimeout(500);
check("new tab starts at top", (await page.evaluate(() => window.scrollY)) < 5, String(await page.evaluate(() => window.scrollY)));
const pad = await page.evaluate(() => parseFloat(getComputedStyle(document.querySelector(".pb-nav")).paddingBottom));
check("bottom padding clears the tab bar", pad > 100, `${pad}px`);

// 3c. Dragging along the tab bar moves the lens and lands on the section under the finger.
await page.evaluate(() => window.scrollTo(0, 0));
await page.waitForTimeout(400);
const capsuleBox = await page.locator(".tabbar-capsule:visible").boundingBox();
await page.mouse.move(capsuleBox.x + capsuleBox.width * 0.1, capsuleBox.y + capsuleBox.height / 2);
await page.mouse.down();
await page.mouse.move(capsuleBox.x + capsuleBox.width * 0.9, capsuleBox.y + capsuleBox.height / 2, { steps: 10 });
await page.mouse.up();
await page.waitForURL(/\/culture$/, { timeout: 15000 }).catch(() => {});
check("drag along the bar switches section", page.url().endsWith("/culture"), page.url());

// 3d. Today always carries the culture section (empty weeks say so rather than vanish).
await page.goto(base + "/", { waitUntil: "networkidle" });
check("today has the culture section", (await page.locator("#culture-h").count()) > 0);

// 4. Saved persists across reloads.
await page.goto(base + "/saved", { waitUntil: "networkidle" });
await page.reload({ waitUntil: "networkidle" });
check("saved item persists", (await page.locator("ul li a").filter({ hasText: headline?.slice(0, 20) ?? "" }).count()) > 0);

// 5. Theme: choose dark in settings, reload, still dark.
await page.goto(base + "/settings", { waitUntil: "networkidle" });
await page.getByRole("radio", { name: "Dark" }).click();
await page.reload({ waitUntil: "networkidle" });
check("theme persists", (await page.evaluate(() => document.documentElement.dataset.theme)) === "dark");

// 6. Preferences: mute a topic, the cookie is written and the brief re-renders.
await page.getByRole("button", { name: /^Arts & culture:/ }).click();
await page.getByRole("button", { name: /^Arts & culture:/ }).click();
const cookie = (await ctx.cookies()).find((c) => c.name === "orbit-prefs");
check("preference cookie written", !!cookie && decodeURIComponent(cookie.value).includes("culture"));

// 7. Search returns results for a word from a live headline.
const word = headline?.split(" ").find((w) => w.length > 5) ?? "election";
await page.goto(base + `/search?q=${encodeURIComponent(word)}`, { waitUntil: "networkidle" });
check("search returns results", (await page.locator("text=/\\d+ results? for/").count()) > 0, word);

// 8. Film, TV and a title page.
await page.goto(base + "/tv", { waitUntil: "networkidle" });
const tvLink = page.locator("section[aria-label='Featured'] h2 a").first();
check("TV list has a featured title", (await tvLink.count()) === 1);
await tvLink.click();
await page.waitForURL(/\/tv\/tv-\d+/);
await page.getByRole("radio", { name: /Watching/ }).click();
await page.reload({ waitUntil: "networkidle" });
check("watch status persists", (await page.getByRole("radio", { name: /Watching/ }).getAttribute("aria-checked")) === "true");

// 8b. Internet Culture: the fifth tab, a trend explainer with sources, and saving a trend.
await page.goto(base + "/culture", { waitUntil: "networkidle" });
check("culture tab in the bar", await page.locator("nav[aria-label='Sections']:visible").getByRole("link", { name: "Culture", exact: true }).isVisible());
check("culture page lists trends", (await page.locator("main h2 a, main h3 a").count()) > 0);
check("coverage limits are stated", (await page.locator("text=don’t offer open trend data").count()) > 0);
await page.locator("a[href^='/culture/']").first().click();
await page.waitForURL(/\/culture\/[a-z0-9]+$/);
await page.locator("#sources-h").waitFor({ timeout: 30_000 });
check("trend explains what it is", (await page.locator("text=What it is").count()) > 0);
check("trend links its sources", (await page.locator("#sources-h + p + ol a[href^='http']").count()) > 0);
const trendName = (await page.locator("h1").textContent())?.trim() ?? "";
await page.getByRole("button", { name: "Save" }).first().click();
await page.goto(base + "/saved", { waitUntil: "networkidle" });
check("saved trend appears", (await page.locator("ul li a").filter({ hasText: trendName.slice(0, 15) }).count()) > 0, trendName);

// 9. PWA: manifest and service worker; offline fallback serves a cached page.
const manifest = await page.request.get(base + "/manifest.webmanifest");
check("manifest served", manifest.ok() && (await manifest.json()).display === "standalone");
await page.goto(base + "/", { waitUntil: "networkidle" });
const swReady = await page.evaluate(async () => {
  if (!("serviceWorker" in navigator)) return false;
  const reg = await Promise.race([navigator.serviceWorker.ready, new Promise((r) => setTimeout(() => r(null), 8000))]);
  return !!reg;
});
check("service worker active", swReady);
if (swReady) {
  await page.reload({ waitUntil: "networkidle" }); // controlled load caches this page
  await ctx.setOffline(true);
  await page.reload({ waitUntil: "domcontentloaded" }).catch(() => {});
  await page.waitForTimeout(500);
  check("offline: cached brief opens", (await page.locator("h1").first().textContent())?.includes("Daily Brief"));
  check("offline: notice shown", (await page.locator("text=You’re offline").count()) > 0);
  await page.goto(base + "/about-not-cached", { waitUntil: "domcontentloaded" }).catch(() => {});
  check("offline: uncached page shows offline screen", (await page.locator("text=This page hasn’t been saved").count()) > 0);
  await ctx.setOffline(false);
}

check("no uncaught page errors", errors.length === 0, errors.slice(0, 2).join(" | "));
await browser.close();
const failed = results.filter((r) => !r.ok).length;
console.log(`\n${results.length - failed}/${results.length} passed`);
process.exit(failed ? 1 : 0);
