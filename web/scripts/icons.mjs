// Rasterises the ORBIT app icon from one SVG source. Run: node scripts/icons.mjs
import sharp from "sharp";
import { writeFileSync } from "node:fs";

// A ringed planet: the ring passes behind the body at the top and in front at the bottom,
// separated by a hairline of background so it reads at 32px.
const mark = (scale, color, bg) => `
  <g transform="translate(256 256) scale(${scale}) rotate(-22)">
    <ellipse cx="0" cy="0" rx="10.4" ry="3.7" fill="none" stroke="${color}" stroke-width="1.25"/>
    <circle cx="0" cy="0" r="5.4" fill="${color}" stroke="${bg}" stroke-width="1.1"/>
    <path d="M -10.4 0 A 10.4 3.7 0 0 0 10.4 0" fill="none" stroke="${bg}" stroke-width="2.6"/>
    <path d="M -10.4 0 A 10.4 3.7 0 0 0 10.4 0" fill="none" stroke="${color}" stroke-width="1.25" stroke-linecap="round"/>
  </g>`;

const icon = (scale, rounded) => `<svg xmlns="http://www.w3.org/2000/svg" viewBox="0 0 512 512">
  <defs><radialGradient id="g" cx="30%" cy="22%" r="95%"><stop offset="0" stop-color="#2f5189"/><stop offset="1" stop-color="#172b4d"/></radialGradient></defs>
  <rect width="512" height="512" rx="${rounded ? 112 : 0}" fill="url(#g)"/>
  ${mark(scale, "#f3efe7", "#22406f")}
</svg>`;

writeFileSync("public/icons/icon.svg", icon(15, true));
const jobs = [
  ["icon-192.png", 192, icon(15, false)],
  ["icon-512.png", 512, icon(15, false)],
  ["maskable-512.png", 512, icon(11.5, false)],
  ["apple-touch-icon.png", 180, icon(14, false)],
  ["favicon-32.png", 32, icon(17, true)],
];
for (const [name, size, svg] of jobs) {
  await sharp(Buffer.from(svg)).resize(size, size).png().toFile(`public/icons/${name}`);
  console.log(name);
}
