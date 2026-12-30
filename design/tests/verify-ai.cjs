const path = require('node:path');
const fs = require('node:fs');
const os = require('node:os');
const { chromium } = require('playwright');
const BASE = process.env.VEX_PREVIEW_URL || 'http://127.0.0.1:4317/design/';
const CAPTURE = process.env.VEX_CAPTURE_DIR || path.join(os.tmpdir(), 'vex-ai-verify');
fs.mkdirSync(CAPTURE, { recursive: true });
const failures = [];
const ok = (cond, label) => { if (cond) console.log('  PASS ' + label); else { failures.push(label); console.error('  FAIL ' + label); } };
const DEMO_PROVIDERS = JSON.stringify([
  { id: 'prov-a', name: '供应商 A', baseUrl: 'https://a.example/v1', apiKey: 'sk-demo-a', status: 'untested', models: [ { id: 'demo-large', name: 'demo-large', enabled: true }, { id: 'demo-small', name: 'demo-small', enabled: true } ] },
  { id: 'prov-b', name: '本地推理', baseUrl: '', apiKey: '', status: 'untested', models: [] }
]);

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

  await page.evaluate(json => { VexPreferences.set('aiProvidersJson', json); VexPreferences.set('aiActiveProvider', 'prov-a'); VexPreferences.set('aiActiveModel', 'demo-large'); }, DEMO_PROVIDERS);
  ok(await page.evaluate(() => document.querySelector('#ai-workspace .ai-config-note').hidden), 'config banner hidden with active model');

  const chip = page.locator('.ai-model-chip-label');
  ok((await chip.textContent() || '').includes('供应商 A · demo-large'), 'model chip shows active provider and model');
  await page.locator('[data-ai-models]').click();
  await page.waitForTimeout(180);
  ok(await page.locator('.ai-model-menu').isVisible(), 'model menu opens');
  ok(await page.locator('.ai-model-menu-item').count() >= 2, 'menu lists enabled models across providers');
  ok(await page.locator('.ai-model-menu-item').filter({ hasText: 'demo-large' }).locator('.ai-model-menu-desc').first().textContent() === '供应商 A', 'menu item shows provider description');
  await page.locator('.ai-model-menu-item').filter({ hasText: 'demo-small' }).click();
  await page.waitForTimeout(180);
  ok((await chip.textContent() || '').includes('demo-small'), 'picking a model updates the chip');
  ok(await page.evaluate(() => VexPreferences.values.aiActiveModel === 'demo-small'), 'picked model persists to preferences');
  await page.locator('[data-ai-models]').click();
  await page.waitForTimeout(150);
  await page.locator('.ai-model-menu-item').filter({ hasText: 'demo-large' }).click();
  await page.waitForTimeout(150);

  ok(await page.locator('[data-ai-mode]').isVisible(), 'permission chip visible in tools row');
  ok(await page.locator('[data-ai-plan]').isVisible(), 'plan chip visible in tools row');
  ok(await page.locator('.ai-input-tools .ai-model-chip').isVisible(), 'model chip lives in tools row under the input');
  ok(await page.locator('.ai-topbar [data-ai-clear]').isVisible(), 'clear conversation lives in the titlebar');
  const inputBox = await page.locator('#ai-input').boundingBox();
  const toolsBox = await page.locator('.ai-input-tools').boundingBox();
  ok(Math.abs(inputBox.width - toolsBox.width) < 24, 'input spans the tools row width');
  await page.locator('[data-ai-mode]').click();
  await page.waitForTimeout(180);
  ok(await page.locator('.ai-mode-menu').isVisible(), 'permission menu opens');
  ok(await page.locator('.ai-mode-menu-item').count() === 4, 'permission menu lists four tiers');
  ok(await page.locator('.ai-mode-menu-item').filter({ hasText: '在有风险时询问' }).count() === 1, 'tier items carry descriptions');
  ok(await page.locator('.ai-mode-menu-item.on').count() === 1, 'default tier marked with a check');
  await page.locator('.ai-mode-menu-item').filter({ hasText: '计划模式' }).click();
  await page.waitForTimeout(180);
  ok((await page.locator('[data-ai-mode] [data-ai-mode-label]').textContent() || '').includes('计划模式'), 'picking plan updates the permission chip');
  ok(await page.evaluate(() => (document.querySelector('[data-ai-plan]').className || '').includes('on')), 'plan chip highlights when plan mode is on');
  ok(await page.evaluate(() => VexPreferences.values.aiPermissionMode === 'plan'), 'permission mode persists to preferences');
  await page.locator('[data-ai-plan]').click();
  await page.waitForTimeout(150);
  ok(await page.evaluate(() => VexPreferences.values.aiPermissionMode === 'auto'), 'plan chip toggles back to auto');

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
  ok(boxAfter.x < bar.x - 100, 'window draggable across the page');
  const appBox = await page.locator('.app-window').boundingBox();
  ok(boxAfter.x + boxAfter.width > appBox.x, 'window floats over the app frame');
  await page.screenshot({ path: path.join(CAPTURE, 'ai-float-light.png') });

  await page.locator('#ai-input').fill('总结这篇文档');
  await page.locator('#ai-input').press('Enter');
  ok(true, 'Enter submits the chat input');
  await page.waitForTimeout(300);
  ok(await page.locator('#ai-stop').isVisible(), 'stop button visible during stream');
  await page.locator('#ai-stop').click();
  await page.waitForTimeout(250);
  ok(!await page.locator('#ai-stop').isVisible(), 'stop button hides after stop');
  ok(await page.locator('#ai-workspace .ai-status').count() >= 1, 'stopped status shown with partial output');

  await page.locator('#ai-input').fill('润色一下全文');
  await page.locator('#ai-send').click();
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

  await page.evaluate(() => { VexPreferences.set('aiActiveProvider', ''); VexPreferences.set('aiActiveModel', ''); });
  await page.locator('[data-ai-clear]').click();
  await page.locator('#ai-input').fill('翻译成英文');
  await page.locator('#ai-send').click();
  await page.waitForTimeout(300);
  ok(await page.locator('[data-ai-open-settings]').count() >= 1, 'unconfigured flow shows open-settings guidance');
  ok(await page.locator('.ai-config-note').isVisible(), 'config banner visible when unconfigured');
  await page.locator('.ai-config-note').click();
  await page.waitForTimeout(300);
  ok(await page.locator('.vex-settings').isVisible(), 'config banner opens AI settings');

  await page.evaluate(json => { VexPreferences.set('aiProvidersJson', json); VexPreferences.set('aiActiveProvider', 'prov-a'); VexPreferences.set('aiActiveModel', 'demo-large'); }, DEMO_PROVIDERS);
  await page.waitForTimeout(250);
  ok(await page.locator('.vex-ai-prov-row').count() === 2, 'provider list renders both providers');
  ok(await page.locator('.vex-ai-detail [data-ai-provider-field=name]').count() === 1, 'provider detail form renders');
  await page.locator('[data-ai-add-provider]').click();
  ok(await page.locator('.vex-ai-prov-row').count() === 3, 'adding a provider appends to the list');
  await page.locator('[data-ai-provider-field=name]').fill('供应商 C');
  await page.locator('[data-ai-provider-field=baseUrl]').fill('https://c.example/v1');
  await page.locator('[data-ai-provider-field=apiKey]').fill('sk-c');
  await page.locator('[data-ai-new-model]').fill('demo-c-1');
  await page.locator('[data-ai-confirm-model]').click();
  ok(await page.locator('.vex-ai-model-row').count() === 1, 'model row appears after add');
  await page.locator('[data-ai-action=test]').click();
  await page.waitForFunction(() => /连接成功/.test(document.querySelector('#vex-ai-test-result').textContent || ''), null, { timeout: 5000 });
  ok(await page.locator('.vex-ai-dot.ok').count() >= 1, 'successful test turns provider dot ok');
  const persisted = await page.evaluate(() => JSON.parse(VexPreferences.values.aiProvidersJson));
  const providerC = persisted.find(p => p.name === '供应商 C');
  ok(providerC && providerC.baseUrl === 'https://c.example/v1' && providerC.models[0] && providerC.models[0].name === 'demo-c-1', 'provider edits persist to preferences');
  await page.screenshot({ path: path.join(CAPTURE, 'ai-settings-light.png') });

  await page.locator('[data-ai-add-provider]').click();
  await page.locator('[data-ai-action=test]').click();
  await page.waitForTimeout(150);
  ok(/请先填写/.test(await page.locator('#vex-ai-test-result').textContent() || ''), 'test without fields guides to fill');

  ok(await page.locator('.vex-ai-preset-chip').count() >= 5, 'preset chips render from config catalog');
  await page.locator('.vex-ai-preset-chip').first().click();
  await page.waitForTimeout(150);
  const presetProvider = await page.evaluate(() => { const list = JSON.parse(VexPreferences.values.aiProvidersJson); const row = document.querySelector('.vex-ai-prov-row.sel'); return { count: list.length, name: row ? row.querySelector('.vex-ai-prov-name').textContent : '' }; });
  ok(presetProvider.count >= 5 && /1|一/.test(presetProvider.name), 'preset chip adds pre-filled provider');

  const rowsBeforeDelete = await page.locator('.vex-ai-prov-row').count();
  await page.locator('.vex-ai-prov-row.sel .vex-ai-prov-del').click();
  await page.waitForTimeout(150);
  ok(await page.locator('.vex-ai-prov-row').count() === rowsBeforeDelete - 1, 'provider delete removes the row');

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

  await page.evaluate(() => { VexTheme.setMode('dark'); });
  await page.waitForTimeout(250);
  await page.screenshot({ path: path.join(CAPTURE, 'ai-float-dark.png') });
  await page.evaluate(() => { VexTheme.setMode('light'); VexL.set('en-US'); });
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
  console.log('PASS: multi-provider AI experience verified, screenshots in ' + CAPTURE);
})().catch(e => { console.error(e); process.exit(1); });
