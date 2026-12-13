'use strict';
const { chromium } = require(process.env.MIPT_PLAYWRIGHT_PATH || 'playwright');
const assert = require('node:assert/strict');
const path = require('node:path');
const { pathToFileURL } = require('node:url');
(async () => {
  const browser = await chromium.launch({ headless: true, ...(process.env.MIPT_BROWSER_PATH ? { executablePath: process.env.MIPT_BROWSER_PATH } : {}) });
  try {
    const root = path.resolve(__dirname, '..');
    const page = await browser.newPage({ viewport: { width: 1280, height: 720 } });
    const errors = []; page.on('pageerror', e => errors.push(e.message));
    await page.addInitScript(() => { Storage.prototype.setItem = () => { throw new Error('Storage disabled for QA'); }; });
    await page.goto(pathToFileURL(path.join(root, 'dist/mipt-survive-rpg/index.html')).href);
    await page.getByRole('button', { name: 'Начать новый день', exact: false }).click();
    assert.match(await page.locator('#save-status').textContent(), /Автосейв недоступен/);
    assert.equal(await page.evaluate(() => document.documentElement.scrollWidth <= innerWidth), true);
    const downloadEvent = page.waitForEvent('download'); await page.getByRole('button', { name: 'Скачать сейв', exact: true }).click();
    await downloadEvent;
    const before = await page.locator('#clock').textContent();
    await page.locator('#save-file').setInputFiles({ name: 'bad.json', mimeType: 'application/json', buffer: Buffer.from('{broken') });
    assert.equal(await page.locator('#clock').textContent(), before);
    await page.screenshot({ path: path.join(root, 'test-results/portable-720p.png'), fullPage: true });
    console.log('PASS: portable build at 1280x720, unavailable storage fallback, manual export, invalid import preserves day');
    await page.setViewportSize({ width: 794, height: 1123 });
    await page.emulateMedia({ media: 'print' });
    await page.goto(pathToFileURL(path.join(root, 'dist/mipt-survive-rpg/docs/defense-brief.html')).href);
    const dimensions = await page.locator('.sheet').evaluate(e => ({ height: e.getBoundingClientRect().height, scroll: e.scrollHeight, bottom: e.querySelector('footer').getBoundingClientRect().bottom }));
    assert.ok(dimensions.scroll <= dimensions.height + 2, JSON.stringify(dimensions));
    await page.screenshot({ path: path.join(root, 'test-results/defense-a4.png'), fullPage: true });
    assert.deepEqual(errors, []);
    console.log('PASS: defense brief fits one A4 page', dimensions);
  } finally { await browser.close(); }
})().catch(error => { console.error(error); process.exitCode = 1; });
