                                                     
const assert = require('node:assert/strict');
const {chromium} = require('playwright');
(async () => {
  const browser = await chromium.launch({headless:true, channel:process.env.VEX_BROWSER_CHANNEL});
  const page = await browser.newPage({viewport:{width:1440,height:900}});
  const errors = [];
  page.on('pageerror', e => errors.push(e.message));
  await page.goto((process.env.VEX_PREVIEW_URL || 'http://127.0.0.1:4317/design/') + 'Vex.html?preview=1&device=desktop&lang=zh-CN');
  page.setDefaultTimeout(4000);
  await page.waitForFunction(() => window.VexAuxiliary && window.VexChapters);
  await page.evaluate(() => VexWorkbench.applyText('cat1 cat2 Cat3 中间 小猫'));
  const content = page.locator('.content-area');
  const top = (await content.boundingBox()).y;
                                            
  await page.keyboard.press('Control+f');
  await page.waitForTimeout(250);
  if (await page.evaluate(() => document.querySelector('#findbar').hidden)) { await page.keyboard.press('Control+f'); await page.waitForTimeout(250); }
  await page.waitForTimeout(300);
  assert.equal(await page.evaluate(() => !document.querySelector('#findbar').hidden), true, 'findbar 应打开');
  for (const [action, label] of [['find-regex', '正则'], ['find-case', '大小写'], ['find-word', '整词']]) {
    const button = page.locator(`[data-action="${action}"]`);
    assert.equal(await button.count(), 1, `${label}开关应存在`);
    assert.equal(await button.getAttribute('aria-pressed'), 'false', `${label}初始未按下`);
    await button.click();
    assert.equal(await button.getAttribute('aria-pressed'), 'true', `${label}点击后按下`);
    await button.click();
    assert.equal(await button.getAttribute('aria-pressed'), 'false', `${label}再点恢复`);
  }
  const query = page.locator('#find-input');
  const count = page.locator('#find-count');
  assert.deepEqual(await page.locator('[data-find-option]').evaluateAll(nodes => nodes.map(n => n.title)), ['区分大小写','查找整个单词','正则表达式']);
  await query.fill('cat');
  assert.equal(await count.textContent(), '1/3');
  await query.press('Enter');
  assert.equal(await count.textContent(), '2/3');
  await query.press('Shift+F3');
  assert.equal(await count.textContent(), '1/3');
  await page.locator('#find-mode').click();
  assert.equal((await content.boundingBox()).y, top);
  assert.equal(await query.inputValue(), 'cat');
  await page.locator('[data-find-option="regex"]').click();
  await query.fill('[');
  assert.equal(await query.getAttribute('aria-invalid'), 'true');
  await query.fill('cat([0-9])');
  await page.locator('#replace-input').fill('dog$1');
  await page.locator('#replace-one').click();
  assert.equal(await count.textContent(), '1/2');
  await page.locator('#replace-all').click();
  assert.equal(await page.locator('#markdown-input').inputValue(), 'dog1 dog2 dog3 中间 小猫');
  await content.click({position:{x:10,y:180}});
  assert.equal(await page.locator('#findbar').isVisible(), false);
  await page.keyboard.press('Control+h');
  assert.equal(await page.locator('#replace-input').isVisible(), true);
  for (const [culture, tip] of [['en-US','Regular expression'], ['ja-JP','正規表現'], ['zh-Hant','正規表示式']]) {
    await page.evaluate(locale => VexL.set(locale), culture);
    assert.equal(await page.locator('[data-find-option="regex"]').getAttribute('title'), tip);
  }
  await page.keyboard.press('Escape');
  assert.equal(await page.locator('#findbar').isVisible(), false);
  assert.equal(errors.length, 0, '页面不应有 JS 错误：' + errors.join(' | '));
  console.log('PASS: findbar 三开关（正则/大小写/整词）存在、可切换、状态回放正确');
  await browser.close();
})().catch(e => { console.error('FAIL:', e.message); process.exit(1); });
