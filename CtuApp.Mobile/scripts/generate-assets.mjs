/**
 * Vygeneruje PNG assety appky ze SVG (brand z redesignu 2027) a piny ročníků z barev v src/theme/tokens.ts.
 * Spuštění: node scripts/generate-assets.mjs   (potřebuje Playwright s Chromiem – jen při změně brandu/ročníků)
 */
import { createRequire } from 'node:module';
import fs from 'node:fs';
import path from 'node:path';
import { fileURLToPath } from 'node:url';

const { chromium } = createRequire(import.meta.url)('playwright');
const root = path.resolve(path.dirname(fileURLToPath(import.meta.url)), '..');
const read = (p) => fs.readFileSync(path.join(root, p), 'utf8');

// Barvy ročníků čteme přímo z tokens.ts, aby zdroj pravdy byl jeden.
const tokens = read('src/theme/tokens.ts');
const accent = /accent: '(#[0-9A-Fa-f]{6})'/.exec(tokens)[1];
const rocnikBlock = /rocnikColors[^{]*{([^}]*)}/.exec(tokens)[1];
const rocniky = [...rocnikBlock.matchAll(/'(\d+)':\s*(?:'(#[0-9A-Fa-f]{6})'|fixed\.accent)/g)].map((m) => [m[1], m[2] ?? accent]);

const logoInner = read('assets/brand/appicon.svg').replace(/<rect[^>]*\/>/, '');
const logoNoBg = (color) => logoInner.replaceAll('fill="white"', `fill="${color}"`);

const pin = (color) => `<svg width="36" height="48" viewBox="0 0 36 48" xmlns="http://www.w3.org/2000/svg">
<path d="M18 46.5C18 46.5 3 29.5 3 18A15 15 0 0 1 33 18C33 29.5 18 46.5 18 46.5Z" fill="${color}" stroke="#000000" stroke-width="2.5" stroke-linejoin="round"/>
<circle cx="18" cy="18" r="5.5" fill="#000000"/></svg>`;

/** [výstup, svg, šířka, výška, měřítko obsahu, pozadí] */
const jobs = [
  ['assets/icon.png', read('assets/brand/appicon.svg'), 1024, 1024, 1, null],
  ['assets/android-icon-foreground.png', logoNoBg('white'), 1024, 1024, 0.62, null],
  ['assets/android-icon-monochrome.png', logoNoBg('white'), 1024, 1024, 0.62, null],
  ['assets/splash-icon.png', logoNoBg('white'), 1024, 1024, 1, null],
  ['assets/notification-icon.png', logoNoBg('white'), 96, 96, 1, null],
  ['assets/favicon.png', read('assets/brand/appicon.svg'), 48, 48, 1, null],
  ...rocniky.map(([r, color]) => [`assets/images/pin_${r}.png`, pin(color), 72, 96, 1, null]),
];

const browser = await chromium.launch();
const page = await browser.newPage({ deviceScaleFactor: 1 });
for (const [out, svg, w, h, scale] of jobs) {
  const sized = svg.replace(/<svg([^>]*?)width="[^"]*"\s+height="[^"]*"/, `<svg$1width="${w * scale}" height="${h * scale}"`);
  await page.setViewportSize({ width: w, height: h });
  await page.setContent(
    `<html><body style="margin:0;width:${w}px;height:${h}px;display:flex;align-items:center;justify-content:center;background:transparent">${sized}</body></html>`,
  );
  await page.screenshot({ path: path.join(root, out), omitBackground: true });
  console.log('✓', out);
}
await browser.close();
