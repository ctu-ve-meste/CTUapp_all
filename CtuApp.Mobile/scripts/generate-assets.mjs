/**
 * Vygeneruje PNG assety appky (ikona, adaptivní ikona, splash, ikona notifikací) ze SVG brandu redesignu 2027.
 * Piny na mapě se kreslí za běhu (src/features/akce/MapMarkers.tsx) z barev v src/theme/tokens.ts.
 * Spuštění: node scripts/generate-assets.mjs   (potřebuje Playwright s Chromiem – jen při změně brandu/ročníků)
 */
import { createRequire } from 'node:module';
import fs from 'node:fs';
import path from 'node:path';
import { fileURLToPath } from 'node:url';

const { chromium } = createRequire(import.meta.url)('playwright');
const root = path.resolve(path.dirname(fileURLToPath(import.meta.url)), '..');
const read = (p) => fs.readFileSync(path.join(root, p), 'utf8');

const logoInner = read('assets/brand/appicon.svg').replace(/<rect[^>]*\/>/, '');
const logoNoBg = (color) => logoInner.replaceAll('fill="white"', `fill="${color}"`);

/** [výstup, svg, šířka, výška, měřítko obsahu, pozadí] */
const jobs = [
  ['assets/icon.png', read('assets/brand/appicon.svg'), 1024, 1024, 1, null],
  ['assets/android-icon-foreground.png', logoNoBg('white'), 1024, 1024, 0.62, null],
  ['assets/android-icon-monochrome.png', logoNoBg('white'), 1024, 1024, 0.62, null],
  ['assets/splash-icon.png', logoNoBg('white'), 1024, 1024, 1, null],
  ['assets/notification-icon.png', logoNoBg('white'), 96, 96, 1, null],
  ['assets/favicon.png', read('assets/brand/appicon.svg'), 48, 48, 1, null],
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
