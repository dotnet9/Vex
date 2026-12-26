                                                                                         
const assert = require('node:assert/strict');
const fs = require('node:fs');
const path = require('node:path');
const {chromium} = require('playwright');
const base = process.env.VEX_PREVIEW_URL || 'http://127.0.0.1:4317/design/';
const output = path.resolve(process.env.VEX_CAPTURE_DIR || path.join(__dirname, '../../artifacts/prototype-workspace-chrome'));
fs.mkdirSync(output, {recursive:true});

(async () => {
  const browser = await chromium.launch({headless:true, ...(process.env.VEX_BROWSER_CHANNEL ? {channel:process.env.VEX_BROWSER_CHANNEL} : {})});
  const page = await browser.newPage({viewport:{width:1440,height:900}}), errors = [];
  page.on('pageerror', error => errors.push(error.message));
  async function open(query = '') {
    await page.goto(base + 'Vex.html?preview=1&device=desktop&' + query);
    await page.waitForFunction(() => window.VexAuxiliary && window.VexChapters);
    await page.waitForTimeout(250);
  }
  async function shot(name) { await page.waitForTimeout(300); await page.screenshot({path:path.join(output, name + '.png')}); }
  async function shown(selector) { await page.locator(selector).waitFor({state:'visible'}); return page.locator(selector).isVisible(); }
  async function closed() { return page.locator('#structure-sidebar').evaluate(el => el.classList.contains('collapsed')); }
  try {
    await open();
    await page.locator('#vex-appearance-menu > summary').click();
    assert.equal(await page.locator('#vex-appearance-menu [data-mode]').count(), 3);
    await page.locator('#vex-appearance-menu [data-mode="light"]').click();
    assert.equal(await page.locator('html').getAttribute('data-theme-mode'), 'light');
    assert.equal(await page.locator('html').getAttribute('data-theme'), 'light');
    assert.equal(await page.locator('#vex-appearance-menu').getAttribute('open'), '', 'Choosing a mode keeps the menu open');
    await shot('appearance-mode-light');
    await page.locator('#vex-appearance-menu [data-mode="dark"]').click();
    assert.equal(await page.locator('html').getAttribute('data-theme-mode'), 'dark');
    assert.equal(await page.locator('html').getAttribute('data-theme'), 'dark');
    await shot('appearance-mode-dark');
    await page.emulateMedia({colorScheme:'light'});
    await page.locator('#vex-appearance-menu [data-mode="system"]').click();
    assert.equal(await page.locator('html').getAttribute('data-theme'), 'light');
    await page.emulateMedia({colorScheme:'dark'});
    await page.waitForFunction(() => document.documentElement.dataset.theme === 'dark');
    assert.equal(await page.locator('html').getAttribute('data-theme'), 'dark');
    assert.equal(await page.locator('#vex-appearance-menu [data-mode="system"]').getAttribute('aria-pressed'), 'true', 'Mode saves without an Apply button');
    assert.equal(await page.evaluate(() => JSON.parse(VexStorage.getItem('vex-design-appearance')).mode), 'system');
    await page.locator('#vex-appearance-menu [data-mode="light"]').click();
    await page.locator('#vex-appearance-menu [data-palette="indigo"]').click();
    assert.equal(await page.locator('html').getAttribute('data-theme-mode'), 'light');
    assert.equal(await page.locator('html').getAttribute('data-palette'), 'indigo');
    await shot('appearance-radio-light');
    await page.locator('#vex-appearance-menu [data-palette="teal"]').click();
    assert.equal(await page.locator('html').getAttribute('data-palette'), 'teal');
    await page.keyboard.press('Escape');
    assert.equal(await page.locator('.view-switch, #edit-source').count(), 0, 'The desktop has one view selector');
    assert.equal(await closed(), true, 'Auxiliary panel starts closed');
    assert.equal(await page.locator('#view-follow-controls').isVisible(), false);
    assert.equal(await page.locator('#edit-options [data-action=typography]').isVisible(), true, 'Single editor keeps formatting accessible');
    const original = await page.evaluate(() => VexWorkbench.text);
    const layouts = ['instant','source','read','map','source-render','source-map','instant-map','three'];
    for (const layout of layouts) {
      await page.locator('#workspace-layout').click();
      await page.locator('[data-layout=' + layout + ']').click();
      assert.equal(await page.evaluate(() => VexWorkspace.current), layout);
      assert.equal(await page.locator('#workspace-layout-menu').isVisible(), false);
      assert.equal(await page.locator('#workspace-layout').evaluate(el => el === document.activeElement), true, 'Choosing a view returns focus');
      assert.equal(await page.evaluate(() => VexWorkbench.text), original, 'View changes preserve the document');
      assert.equal(await page.locator('#view-surface > .view-panel.active-view, #view-surface .view-split .view-panel.active-view').count(), 1);
    }
    await page.locator('#workspace-layout').click();
    await page.keyboard.press('Home');
    assert.equal(await page.evaluate(() => document.activeElement.dataset.layout), 'instant');
    await page.keyboard.press('ArrowRight'); await page.keyboard.press('Enter');
    assert.equal(await page.evaluate(() => VexWorkspace.current), 'source');
    await page.locator('#workspace-layout').click(); await page.keyboard.press('Escape');
    assert.equal(await page.locator('#workspace-layout-menu').isVisible(), false);
    assert.equal(await page.locator('#workspace-layout').evaluate(el => el === document.activeElement), true);

    await page.evaluate(() => VexWorkspace.setLayout('read'));
    assert.equal(await page.locator('#edit-options').isVisible(), false);
    await page.locator('.reading-zoom .zoom-range').press('End');
    assert.equal(await page.evaluate(() => Number(VexPreferences.values.zoom)), 200, 'Floating reading zoom remains keyboard accessible');
    await page.locator('.reading-zoom .zoom-reset').click();
    assert.equal(await page.evaluate(() => Number(VexPreferences.values.zoom)), 100);
    const width = await page.locator('#markdown-preview').evaluate(el => el.getBoundingClientRect().width);
    assert.ok(width <= 820, 'Reading has a comfortable maximum line width');
    await page.locator('#outline-toggle').click();
    assert.equal(await closed(), false);
    await page.locator('#auxiliary-outline').waitFor({state:'visible'});
    assert.equal(await page.locator('#auxiliary-outline').isVisible(), true);
    await page.locator('#outline-filter').fill('没有匹配的章节');
    assert.match(await page.locator('#outline-body').innerText(), /没有匹配的标题/);
    await page.locator('[data-action=clear-outline-search]').click();
    assert.ok(await page.locator('#outline-body .structure-item').count() > 0);
    await shot('reading-outline');
    assert.equal(await page.locator('#sb-wordcount').evaluate(el => el.tagName), 'SPAN');
    assert.equal(await page.locator('#sb-wordcount').getAttribute('data-action'), null);
    assert.equal(await page.locator('.document-statusbar').count(), 0, 'Window has no status bar');
    assert.equal(await page.locator('#auxiliary-info, #layer-properties, #layer-statistics').count(), 0);
    assert.equal(await page.evaluate(() => JSON.stringify(VexProto.menuData).includes('dlg-properties') || JSON.stringify(VexProto.menuData).includes('dlg-statistics')), false);
    const countBox = await page.locator('#sb-wordcount').boundingBox();
    assert.equal(await page.evaluate(({x, y}) => document.elementFromPoint(x, y).id === 'sb-wordcount', {x:countBox.x + 2, y:countBox.y + 2}), false, 'Floating word count lets pointer events reach the document');
    await page.mouse.click(countBox.x + 2, countBox.y + 2);
    assert.equal(await closed(), false, 'Word count leaves the outline open');
    assert.equal(await page.locator('#outline-toggle').getAttribute('aria-pressed'), 'true');
    const count = await page.locator('#sb-wordcount').innerText();
    await page.evaluate(() => VexWorkbench.applyText(VexWorkbench.text + '\n\n新增的字数。'));
    assert.notEqual(await page.locator('#sb-wordcount').innerText(), count, 'Status word count updates during editing');
    assert.equal(await page.locator('.titlebar-document .doc-dot').isVisible(), true);
    await page.evaluate(() => VexWorkspace.setLayout('source'));
    await page.locator('#markdown-input').evaluate(el => { el.focus(); el.setSelectionRange(0, 6); el.dispatchEvent(new Event('select')); });
    assert.match(await page.locator('#sb-wordcount').innerText(), /选中 \d+ · 字数 \d+/);
    await page.keyboard.press('Alt+Enter');
    assert.equal(await page.locator('.overlay:not([hidden])').count(), 0, 'Removed properties shortcut has no dialog');
    await page.keyboard.press('Escape');
    assert.equal(await closed(), true);
    assert.equal(await page.locator('#outline-toggle').evaluate(el => el === document.activeElement), true);
    await page.locator('#outline-toggle').click();
    await shot('source-outline');
    await page.locator('#structure-splitter').focus();
    const beforeResize = Number(await page.locator('#structure-splitter').getAttribute('aria-valuenow'));
    await page.keyboard.press('ArrowLeft');
    assert.ok(Number(await page.locator('#structure-splitter').getAttribute('aria-valuenow')) > beforeResize);
    await page.keyboard.press('Escape'); assert.equal(await closed(), true);

    await open('layout=map');
    await page.locator('#map-zoom-range').press('End');
    assert.equal(await page.evaluate(() => VexWorkbench.state.scale), 2, 'Floating map zoom remains keyboard accessible');
    await page.locator('.map-controls .zoom-reset[data-action="map-fit"]').click();                              
    const sample = '# 文章\n\n## 甲章\n\n甲的正文。\n\n### 子节\n\n子节保留。\n\n## 乙章\n\n乙的正文。\n';
    await page.evaluate(value => {
      VexWorkbench.applyText(value); VexWorkbench.fit();
      VexWorkbench.selectNode(VexWorkbench.state.nodes.find(node => node.text === '甲章'));
    }, sample);
    assert.equal(await shown('#node-inspector'), true, 'Selecting a chapter opens the map inspector');
    await page.locator('#chapter-title-input').fill('修改后的甲章');
    await page.locator('#chapter-title-input').press('Tab');
    assert.match(await page.evaluate(() => VexWorkbench.text), /## 修改后的甲章/);
    await page.locator('#chapter-body-input').fill('在统一面板中修改正文。');
    await page.locator('#chapter-body-input').press('Tab');
    assert.match(await page.evaluate(() => VexWorkbench.text), /在统一面板中修改正文。[\s\S]*### 子节\n\n子节保留。/);
    await page.waitForFunction(() => { const f = document.querySelector('.chapter-feedback'); return f && !f.hidden; }, null, {timeout: 5000});
    await page.evaluate(() => document.querySelector('.chapter-feedback button').click());
    assert.match(await page.evaluate(() => VexWorkbench.text), /甲的正文。/);
    await page.evaluate(() => VexWorkbench.selectNode(VexWorkbench.state.nodes.find(node => node.text === '修改后的甲章')));
    await shot('chapter-details');
    await page.locator('#outline-toggle').click();
    await page.keyboard.press('Escape');
    assert.equal(await closed(), true);
    await page.locator('#outline-toggle').click();
    assert.equal(await shown('#auxiliary-outline'), true, 'Closing and reopening preserves the outline');
    await page.evaluate(() => VexWorkbench.loadDocument(1));
    await page.locator('#layer-unsaved [data-intent=cancel]').click();
    assert.match(await page.evaluate(() => VexWorkbench.text), /修改后的甲章/, 'Cancelling a document switch preserves changes');

    await open('layout=read');
    assert.equal(await closed(), true);
    const guideOriginal = await page.evaluate(() => VexWorkbench.text);
    await page.evaluate(() => VexGuide.start());
    await page.locator('[data-tour=start]').click();
    await page.locator('[data-tour=skip]').click();
    await page.waitForFunction(() => document.querySelector('.app-window').dataset.guideStep === '2');
    await page.waitForFunction(() => document.querySelector('.tour-feedback')?.textContent.includes('大纲会列出所有标题'));
    assert.equal(await closed(), false, 'Guide act 2 opens the outline');
    await page.locator('[data-tour=continue]').click();
    await page.waitForFunction(() => document.querySelector('.tour-feedback')?.textContent.includes('大纲点一下，正文就到位'));
    await page.locator('[data-tour=skip]').click();
    await page.waitForFunction(() => document.querySelector('.app-window').dataset.guideStep === '3');
    await page.keyboard.press('Escape');
    assert.equal(await page.evaluate(() => VexGuide.active), false);
    assert.equal(await page.evaluate(() => VexWorkbench.text), guideOriginal, 'Guide restores the document');
    assert.equal(await page.evaluate(() => VexWorkspace.current), 'read', 'Guide restores the layout');
    assert.equal(await closed(), true, 'Guide restores the closed outline');

    for (const viewport of [{width:1440,height:900},{width:1024,height:768},{width:800,height:480}]) {
      await page.setViewportSize(viewport);
      for (const layout of ['instant','read','three']) {
        await open('layout=' + layout + '&scenario=long-files');
        const before = await page.locator('#view-surface').boundingBox();
        await page.locator('#outline-toggle').click();
        await page.waitForTimeout(300);
        const result = await page.evaluate(() => {
          const r = selector => document.querySelector(selector).getBoundingClientRect().toJSON();
          return {sidebar:r('#structure-sidebar'), surface:r('#view-surface'), body:r('.window-body'),
            files:r('.files-footer'), settings:r('.rail-bottom'), tools:r('.document-tools'), count:r('#sb-wordcount'),
            title:r('.titlebar-document'), selector:r('#workspace-layout'),
            appearanceRight:document.querySelector('#vex-appearance-menu').getBoundingClientRect().right,
            languageLeft:document.querySelector('#vex-language-menu').getBoundingClientRect().left,
            languageRight:document.querySelector('#vex-language-menu').getBoundingClientRect().right,
            captionLeft:document.getElementById('caption-btns').getBoundingClientRect().left,
            overflow:document.querySelector('.document-tools').scrollWidth-document.querySelector('.document-tools').clientWidth,
            overlay:document.querySelector('.workspace').classList.contains('auxiliary-overlay')};
        });
        assert.ok(result.sidebar.right <= viewport.width && result.sidebar.bottom <= viewport.height, 'Auxiliary panel stays inside the window ' + JSON.stringify({vp: viewport, layout: layout, sidebar: result.sidebar}));
        assert.ok(result.appearanceRight <= result.languageLeft + 1 && result.languageRight <= result.captionLeft + 1, 'Titlebar controls keep order: appearance, language, caption buttons');
        assert.ok(Math.abs(result.surface.bottom - result.body.bottom) <= 1, 'Document uses the full window height below the titlebar');
        for (const footer of [result.files, result.settings]) assert.ok(Math.abs(footer.bottom - result.body.bottom) <= 1, 'File tools and settings sit at the window bottom');
        assert.ok(result.tools.right <= result.body.right && result.tools.bottom <= result.body.bottom && result.overflow <= 1, 'Floating tools stay inside the window');
        assert.ok(result.body.bottom - result.count.bottom <= 10 && result.body.right - result.count.right <= 14, 'Word count floats in the bottom right corner');
        if (result.overlay) assert.ok(Math.abs(result.surface.width - before.width) < 1, 'Overlay panel preserves document width');
        await shot(layout + '-outline-' + viewport.width);
        await page.keyboard.press('Escape');
        await shot(layout + '-' + viewport.width);
      }
    }
    await page.setViewportSize({width:1440,height:900});
    await open('theme=dark&layout=three'); await shot('three-dark');
    await page.locator('#outline-toggle').click(); await shot('three-outline-dark');
    await open('theme=dark&layout=map');
    await page.evaluate(() => VexWorkbench.selectNode(VexWorkbench.state.nodes.find(node => node.kind === 'heading' && !node.isRoot)));
    await shot('chapter-dark');
    await open('platform=macos&layout=instant');
    const macos = await page.evaluate(() => {
      const r = selector => { const el = document.querySelector(selector); return el ? el.getBoundingClientRect().toJSON() : null; };
      const visible = selector => { const el = document.querySelector(selector); return !!el && getComputedStyle(el).display !== 'none'; };
      return { captionLeft:r('#caption-btns') ? document.getElementById('caption-btns').getBoundingClientRect().left : null,
        captionRight:document.getElementById('caption-btns').getBoundingClientRect().right,
        outlineLeft:document.getElementById('outline-toggle').getBoundingClientRect().left,
        brandShown:visible('.titlebar .brand'), menuShown:visible('.titlebar .tb-menu'),
        dots:Array.from(document.querySelectorAll('#caption-btns .caption-btn')).map(el => getComputedStyle(el).borderRadius) };
    });
    assert.ok(macos.captionLeft !== null && macos.captionLeft < 60, 'macOS traffic lights sit at the titlebar left edge');
    assert.ok(!macos.brandShown && !macos.menuShown, 'macOS hides the in-window brand and menus (system menu bar hosts them)');
    assert.ok(macos.captionRight < macos.outlineLeft, 'macOS keeps appearance/language/outline toggles right of the lights');
    assert.ok(macos.dots.length === 3 && macos.dots.every(radius => radius.endsWith('50%') || radius === '12px'), 'macOS caption buttons render as round traffic-light dots');
    await shot('titlebar-macos');
    await open('layout=instant');
    assert.deepEqual(errors, [], 'Browser runtime errors');
    console.log('PASS: eight view combinations, keyboard/focus, reading width, outline, live status counts, chapter editing/undo, file menu, long names and 800–1440px light/dark layouts.');
    console.log('Screenshots: ' + output);
  } catch (error) { await shot('failure'); throw error; }
  finally { await browser.close(); }
})().catch(error => { console.error(error); process.exitCode = 1; });
