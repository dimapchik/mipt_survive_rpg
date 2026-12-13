'use strict';
// Optional UI verification: install Playwright separately, or point MIPT_PLAYWRIGHT_PATH
// to an existing package. It is not a dependency of the game or portable build.
const { chromium } = require(process.env.MIPT_PLAYWRIGHT_PATH || 'playwright');
const assert = require('node:assert/strict');
const fs = require('node:fs');
const path = require('node:path');
const { pathToFileURL } = require('node:url');
(async () => {
  const browser = await chromium.launch({ headless: true, ...(process.env.MIPT_BROWSER_PATH ? { executablePath: process.env.MIPT_BROWSER_PATH } : {}) });
  try {
    const page = await browser.newPage({ viewport: { width: 1440, height: 1000 } });
    const errors = []; page.on('pageerror', error => errors.push(error.message));
    const output = path.join(__dirname, '..', 'test-results'); fs.mkdirSync(output, { recursive: true });
    await page.goto(process.env.MIPT_TEST_URL || 'http://127.0.0.1:4173');
    await page.getByRole('button', { name: 'Начать новый день', exact: false }).click();
    const state = async () => page.evaluate(() => { window.dispatchEvent(new Event('blur')); return JSON.parse(localStorage.getItem('mipt-survive-rpg.v1')); });
    async function walk(x, y) {
      await page.locator('#world').focus();
      for (let step = 0; step < 100; step++) {
        const p = (await state()).player;
        const dx = x - p.x, dy = y - p.y;
        if (Math.abs(dx) < 7 && Math.abs(dy) < 7) return;
        const horizontal = Math.abs(dx) > Math.abs(dy);
        const key = horizontal ? (dx > 0 ? 'ArrowRight' : 'ArrowLeft') : (dy > 0 ? 'ArrowDown' : 'ArrowUp');
        const distance = Math.abs(horizontal ? dx : dy);
        await page.keyboard.down(key);
        await page.waitForTimeout(Math.min(300, Math.max(35, distance / 185 * 1000)));
        await page.keyboard.up(key);
      }
      throw new Error(`Could not walk to ${x},${y}; state=${JSON.stringify((await state()).player)}`);
    }
    await walk(250, 475); await page.keyboard.press('KeyE');
    assert.equal((await state()).inventory.notes, 1);
    await page.keyboard.press('KeyI'); await page.getByRole('button', { name: 'Использовать', exact: true }).click();
    await page.getByRole('button', { name: 'Вернуться', exact: true }).click();
    assert.equal((await state()).player.theory, 2);
    await walk(110, 535); await page.keyboard.press('KeyE');
    assert.equal((await state()).inventory.apple, 1);
    await page.screenshot({ path: path.join(output, 'campus.png'), fullPage: true });
    for (const point of [[192, 540], [192, 615], [370, 615], [370, 325], [192, 325], [192, 235], [140, 210]]) await walk(...point);
    await page.keyboard.press('KeyE');
    await page.getByRole('button', { name: 'Разобрать теорию', exact: false }).click();
    await page.getByRole('button', { name: 'Разобрать теорию', exact: false }).click();
    await page.getByRole('button', { name: 'Вернуться в кампус', exact: true }).click();
    await page.getByRole('button', { name: '+1 теория', exact: true }).click();
    const beforeReload = await state();
    await page.reload(); await page.getByRole('button', { name: 'Продолжить', exact: false }).click();
    assert.deepEqual(await state(), beforeReload);
    console.log('PASS: movement, NPC, pickup/use, progression, autosave/reload');
    for (const point of [[192, 235], [192, 325], [370, 325], [370, 615], [192, 615], [192, 540], [135, 455]]) await walk(...point);
    await page.keyboard.press('KeyE'); await page.getByRole('button', { name: 'Поспать', exact: false }).click();
    await page.getByRole('button', { name: 'Вернуться в кампус', exact: true }).click();
    for (const point of [[192, 540], [192, 615], [370, 615], [370, 325], [800, 325], [800, 235]]) await walk(...point);
    await page.keyboard.press('KeyE'); await page.screenshot({ path: path.join(output, 'exam.png'), fullPage: true });
    await page.getByRole('button', { name: 'Объяснить теорему', exact: false }).click();
    assert.equal((await state()).phase, 'won');
    await page.screenshot({ path: path.join(output, 'victory.png'), fullPage: true });
    const saveDownload = page.waitForEvent('download'); await page.getByRole('button', { name: 'Скачать сохранение', exact: true }).click();
    const download = await saveDownload; await download.saveAs(path.join(output, 'roundtrip-save.json'));
    assert.equal(JSON.parse(fs.readFileSync(path.join(output, 'roundtrip-save.json'), 'utf8')).phase, 'won');
    console.log('PASS: complete UI route, exam victory, save download');
    const portable = await browser.newPage({ viewport: { width: 1280, height: 900 } });
    portable.on('pageerror', error => errors.push(error.message));
    await portable.goto(pathToFileURL(path.join(__dirname, '..', 'index.html')).href);
    await portable.getByRole('button', { name: 'Начать новый день', exact: false }).click();
    await portable.locator('#save-file').setInputFiles({ name: 'bad.json', mimeType: 'application/json', buffer: Buffer.from('{broken') });
    assert.match(await portable.locator('#notice').textContent(), /Не удалось/);
    await portable.locator('#save-file').setInputFiles(path.join(output, 'roundtrip-save.json'));
    assert.equal(await portable.locator('#modal-title').textContent(), 'Зачёт в зачётке.');
    await portable.getByRole('button', { name: 'Ещё один день', exact: false }).click();
    await portable.getByRole('button', { name: 'Начать новый день', exact: false }).click();
    await portable.setViewportSize({ width: 780, height: 1000 });
    assert.equal(await portable.evaluate(() => document.documentElement.scrollWidth <= innerWidth), true);
    await portable.screenshot({ path: path.join(output, 'compact.png'), fullPage: true });
    assert.deepEqual(errors, []);
    console.log('PASS: file:// launch, invalid-save rejection, imported terminal state, restart, compact layout, no JS errors');
  } finally { await browser.close(); }
})().catch(error => { console.error(error); process.exitCode = 1; });
