const path = require('node:path');
const fs = require('node:fs');
const os = require('node:os');
const { chromium } = require('playwright');
const BASE = process.env.VEX_PREVIEW_URL || 'http://127.0.0.1:4317/design/';
const CAPTURE = process.env.VEX_CAPTURE_DIR || path.join(os.tmpdir(), 'vex-ai-verify');
fs.mkdirSync(CAPTURE, { recursive: true });
const failures = [];
const ok = (cond, label) => { if (cond) console.log('  PASS ' + label); else { failures.push(label); console.error('  FAIL ' + label); } };

(async () => {
  const browser = await chromium.launch({ headless: true });
  const page = await browser.newPage({ viewport: { width: 1440, height: 900 } });
  page.on('pageerror', e => failures.push('pageerror: ' + String(e && e.message || e).slice(0, 160)));

  await page.goto(BASE + 'Vex.html?preview=1&scenario=ai', { waitUntil: 'load' });
  await page.waitForFunction(() => window.VexAiPanel && window.VexPreferences && VexPreferences.adapter, null, { timeout: 20000 });
  ok(await page.locator('#ai-workspace').isVisible(), 'floating window visible via ?scenario=ai');
  ok(await page.evaluate(() => getComputedStyle(document.getElementById('ai-workspace')).position === 'fixed'), 'window is position:fixed');
  ok(await page.locator('#instant-pane').isVisible(), 'main document still visible (no takeover)');
  ok(await page.evaluate(() => parseInt(getComputedStyle(document.querySelector('.window-body')).paddingRight, 10) === 0), 'main window layout untouched');

  await page.evaluate(() => { VexPreferences.set('aiBaseUrl', 'https://api.deepseek.com/v1'); VexPreferences.set('aiApiKey', 'sk-demo'); VexPreferences.set('aiModel', 'deepseek-chat'); });
  ok(await page.evaluate(() => document.querySelector('#ai-workspace .ai-config-note').hidden), 'config banner hidden when configured');

  const opBtn = page.locator('[data-ai-op]').filter({ hasText: '转到阅读视图' }).first();
  await opBtn.click();
  await page.waitForTimeout(300);
  ok(await page.evaluate(() => document.querySelector('.workspace').dataset.view === 'read'), 'op chip switches app to reading view');
  await page.evaluate(() => VexProto.handleAction('view-edit'));
  await page.waitForTimeout(200);
  ok(await page.evaluate(() => document.querySelector('.workspace').dataset.view === 'edit'), 'back to editing view');

  const darkBtn = page.locator('[data-ai-op]').filter({ hasText: '切换深色主题' }).first();
  await darkBtn.click();
  await page.waitForTimeout(250);
  ok(await page.evaluate(() => VexTheme.state.mode === 'dark'), 'op chip switches theme to dark');
  await page.evaluate(() => VexTheme.setMode('light'));
  await page.waitForTimeout(200);

  const bar = await page.locator('.ai-topbar').boundingBox();
  await page.mouse.move(bar.x + 150, bar.y + bar.height / 2);
  await page.mouse.down();
  await page.mouse.move(bar.x + 150 - 180, bar.y + bar.height / 2 + 60, { steps: 8 });
  await page.mouse.up();
  await page.waitForTimeout(150);
  const boxAfter = await page.locator('#ai-workspace').boundingBox();
  ok(Math.abs(boxAfter.x - (bar.x + 150 - (bar.x + 150 - boxAfter.x))) >= 0 && boxAfter.x < bar.x - 100, 'window draggable across the page');
  const appBox = await page.locator('.app-window').boundingBox();
  ok(boxAfter.x + boxAfter.width > appBox.x, 'window floats over the app frame');
  await page.screenshot({ path: path.join(CAPTURE, 'ai-float-light.png') });

  await page.locator('[data-ai-run="summarize"]').click();
  await page.waitForTimeout(300);
  ok(await page.locator('#ai-stop').isVisible(), 'stop button visible during stream');
  await page.locator('#ai-stop').click();
  await page.waitForTimeout(250);
  ok(!await page.locator('#ai-stop').isVisible(), 'stop button hides after stop');
  ok(await page.locator('#ai-workspace .ai-status').count() >= 1, 'stopped status shown with partial output');

  await page.locator('[data-ai-run="polish"]').click();
  await page.waitForFunction(() => {
    const msgs = document.querySelectorAll('#ai-workspace .ai-msg.assistant');
    const last = msgs[msgs.length - 1];
    return last && last.querySelector('[data-ai-copy]');
  }, null, { timeout: 20000 });
  ok(true, 'polish stream completes with result actions');

  const docBefore = await page.evaluate(() => VexPreferences.adapter.getText().length);
  await page.locator('[data-ai-insert]').last().click();
  await page.waitForTimeout(250);
  const docAfter = await page.evaluate(() => VexPreferences.adapter.getText().length);
  ok(docAfter > docBefore, 'insert-at-cursor grows document text');

  await page.locator('#ai-input').fill('切到阅读视图');
  await page.locator('#ai-send').click();
  await page.waitForFunction(() => {
    const msgs = document.querySelectorAll('#ai-workspace .ai-msg.assistant');
    const last = msgs[msgs.length - 1];
    return last && last.querySelector('.ai-msg-actions');
  }, null, { timeout: 20000 });
  ok(await page.evaluate(() => {
    const msgs = document.querySelectorAll('#ai-workspace .ai-msg.assistant');
    const last = msgs[msgs.length - 1];
    return last && last.querySelectorAll('[data-ai-op]').length >= 2;
  }), 'intent reply carries matched op chips');

  await page.evaluate(() => { VexPreferences.set('aiBaseUrl', ''); VexPreferences.set('aiApiKey', ''); VexPreferences.set('aiModel', ''); });
  await page.locator('[data-ai-clear]').click();
  await page.locator('[data-ai-run="translate"]').click();
  await page.waitForTimeout(300);
  ok(await page.locator('[data-ai-open-settings]').count() >= 1, 'unconfigured flow shows open-settings guidance');
  ok(await page.locator('.ai-config-note').isVisible(), 'config banner visible when unconfigured');
  await page.locator('.ai-config-note').click();
  await page.waitForTimeout(300);
  ok(await page.locator('.vex-settings').isVisible(), 'config banner opens AI settings');

  await page.evaluate(() => VexPreferences.open('ai'));
  await page.waitForTimeout(350);
  ok(await page.locator('[data-ai-field=aiBaseUrl]').count() === 1, 'settings AI page renders');
  await page.locator('[data-ai-action=test]').click();
  await page.waitForTimeout(200);
  const missing = await page.locator('#vex-ai-test-result').textContent();
  ok(/填写/.test(missing || ''), 'test connection without config guides to fill fields');
  await page.evaluate(() => { VexPreferences.set('aiBaseUrl', 'https://api.deepseek.com/v1'); VexPreferences.set('aiApiKey', 'sk-demo'); VexPreferences.set('aiModel', 'deepseek-chat'); });
  await page.waitForTimeout(250);
  await page.locator('[data-ai-action=test]').click();
  await page.waitForFunction(() => {
    const text = document.querySelector('#vex-ai-test-result').textContent || '';
    return /连接/.test(text) && !/正在/.test(text);
  }, null, { timeout: 5000 });
  const okText = await page.locator('#vex-ai-test-result').textContent();
  ok(/连接成功/.test(okText || ''), 'test connection success');
  await page.screenshot({ path: path.join(CAPTURE, 'ai-settings-light.png') });
  await page.keyboard.press('Escape');
  await page.waitForTimeout(300);

  await page.keyboard.press('F1');
  await page.waitForTimeout(250);
  await page.locator('.cp-input').fill('AI');
  await page.waitForTimeout(250);
  ok(await page.locator('.cp-item').count() >= 5, 'palette lists AI commands');
  await page.keyboard.press('Escape');

  await page.keyboard.press('Escape');
  await page.waitForTimeout(200);
  ok(await page.locator('#ai-workspace').isHidden(), 'Escape closes the floating window');
  await page.evaluate(() => VexAiPanel.show());
  await page.waitForTimeout(200);

  await page.screenshot({ path: path.join(CAPTURE, 'ai-float-dark.png'), clip: undefined });
  await page.evaluate(() => VexL.set('en-US'));
  await page.waitForTimeout(500);
  const railLabel = await page.locator('#mode-ai').getAttribute('aria-label');
  ok(!/[\u3400-\u9fff]/.test(railLabel || ''), 'rail label translated in en-US');
  const titleText = await page.locator('.ai-title span').textContent();
  ok(/AI/.test(titleText || ''), 'floating title rendered in en-US');
  await page.screenshot({ path: path.join(CAPTURE, 'ai-float-en.png') });

  await browser.close();
  if (failures.length) {
    console.error('verify-ai failed (' + failures.length + '): ' + failures.join(' | '));
    process.exit(1);
  }
  console.log('PASS: floating AI window verified, screenshots in ' + CAPTURE);
})().catch(e => { console.error(e); process.exit(1); });
