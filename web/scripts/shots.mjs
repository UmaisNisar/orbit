// Visual QA: renders pages at phone and desktop sizes in both themes.
// Usage: node scripts/shots.mjs [baseUrl] [outDir] [paths...]
// Uses Playwright's default headless Chromium only (other channels log failed Windows
// logons on this machine; see the repo README).
import { chromium } from "playwright";
import { mkdirSync } from "node:fs";
import { join } from "node:path";

const base = process.argv[2] ?? "http://localhost:3000";
const out = process.argv[3] ?? "shots";
const paths = process.argv.slice(4).length ? process.argv.slice(4) : ["/"];
mkdirSync(out, { recursive: true });

const viewports = [
  { name: "phone", width: 390, height: 844, isMobile: true, hasTouch: true, deviceScaleFactor: 2 },
  { name: "desktop", width: 1440, height: 900, isMobile: false, hasTouch: false, deviceScaleFactor: 1 },
];
const themes = (process.env.THEMES ?? "light,dark").split(",");
const full = process.env.FULL !== "0";

const browser = await chromium.launch();
for (const vp of viewports.filter((v) => !process.env.ONLY || v.name === process.env.ONLY)) {
  for (const theme of themes) {
    const ctx = await browser.newContext({ ...vp, viewport: { width: vp.width, height: vp.height }, colorScheme: theme });
    await ctx.addCookies([{ name: "orbit-theme", value: theme, url: base }, { name: "orbit-tz", value: "America%2FToronto", url: base }]);
    const page = await ctx.newPage();
    page.on("pageerror", (e) => console.log(`[pageerror ${vp.name}] ${e.message}`));
    page.on("console", (m) => m.type() === "error" && console.log(`[console ${vp.name}] ${m.text().slice(0, 300)}`));
    for (const p of paths) {
      const res = await page.goto(base + p, { waitUntil: "networkidle", timeout: 90_000 });
      await page.waitForTimeout(600);
      const stem = `${p.replace(/[^a-z0-9]+/gi, "_") || "home"}-${vp.name}-${theme}`;
      if (process.env.SCROLLS) {
        for (const y of process.env.SCROLLS.split(",").map(Number)) {
          await page.evaluate((top) => window.scrollTo(0, top), y);
          await page.waitForTimeout(450);
          const file = join(out, `${stem}-${y}.png`);
          await page.screenshot({ path: file });
          console.log(res?.status(), file);
        }
      } else {
        const file = join(out, `${stem}.png`);
        await page.screenshot({ path: file, fullPage: full });
        console.log(res?.status(), file);
      }
    }
    await ctx.close();
  }
}
await browser.close();
