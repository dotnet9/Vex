const fs = require('node:fs');
const path = require('node:path');
const {chromium} = require('playwright');
const base = process.env.VEX_PREVIEW_URL || 'http://127.0.0.1:4317/design/';
const output = path.resolve(process.argv[2] || path.join(__dirname, '../../artifacts/prototype-parity'));
const sample = fs.readFileSync(path.join(__dirname, 'fixtures/parity-sample.md'), 'utf8');
const env = process.env;
const width = Number(env.VEX_PARITY_WIDTH || 1440);
const height = Number(env.VEX_PARITY_HEIGHT || 900);
const scale = Number(env.VEX_PARITY_SCALE || 1);
const params = new URLSearchParams({preview:'1', lang:env.VEX_PARITY_LANGUAGE || 'zh-CN',
  theme:env.VEX_PARITY_THEME || 'light', palette:env.VEX_PARITY_PALETTE || 'indigo',
  typography:env.VEX_PARITY_TYPOGRAPHY || 'Simple',
  platform:env.VEX_PARITY_PLATFORM || 'windows'});
const scenes = [
  '01-instant', '02-source', '03-read', '04-map', '05-source-render', '06-three',
  '07-appearance-menu', '08-preferences', '09-typography-gallery', '10-presentation', '11-templates',
  '12-find', '13-replace', '14-file-menu', '15-view-menu', '16-submenu-recent', '17-submenu-export',
  '18-submenu-encoding', '19-dlg-rename', '20-dlg-delete', '21-dlg-about', '22-dlg-error',
  '23-dlg-error-detail', '24-notice-save-error', '25-dialog-compare', '26-notice-external',
  '27-notice-drafts', '28-dialog-recover', '29-git-hero', '30-git-changes', '31-git-diff',
  '32-git-diff-image', '33-git-history', '34-git-branch-pop', '35-palette-filtered',
  '36-mermaid-picker', '37-map-settings', '38-node-inspector', '39-save-details',
  '40-welcome-empty', '41-element-context-menu'
];

async function prepare(page, n) {
  const click = selector => page.locator(selector).first().evaluate(el => el.click());
  const action = key => page.evaluate(k => VexProto.handleAction(k), key);
  const visible = selector => page.locator(selector).first().waitFor({state:'visible'});
  const scenario = n === 40 ? '&scenario=empty' : '';
  await page.goto(base + 'Vex.html?' + params + scenario, {waitUntil:'domcontentloaded'});
  await page.waitForFunction(() => window.VexWorkspace && window.VexChapters && window.VexWorkbench);
  const bounds = await page.locator('.app-window').boundingBox();
  if (bounds && (bounds.width !== width || bounds.height !== height)) {
    await page.setViewportSize({width:width+Math.round(2*bounds.x),height:height+Math.round(2*bounds.y)});
  }
  if (n === 40) return visible('.workspace-empty #workspace-welcome');
  await page.evaluate(text => {
    window.VexUpdate?.setScenario?.('current');
    VexWorkbench.applyText(text);
    VexWorkbench.setFollow(false);
    if (document.querySelector('#file-list .file-directory')) document.querySelector('#files-toggle').click();
    document.querySelector('.files-sort-menu [data-sort-key="name-asc"]').click();
  }, sample);
  const layout = ({2:'source',3:'read',4:'map',5:'source-render',6:'three',37:'map',38:'map'})[n] || 'instant';
  if (layout === 'read' || layout === 'map') {
    await click('.workspace-tabs [data-view-link="' + layout + '"]');
  } else {
    await click('#workspace-layout');
    await click('#workspace-layout-menu [data-layout="' + layout + '"]');
  }
  await visible(({source:'#source-pane', read:'#reading-pane', map:'.map-node-button',
    'source-render':'#reading-pane', three:'.map-node-button'})[layout] || '#instant-content');
  await page.waitForTimeout(350);
  if (n <= 6) return;
  if (n >= 14 && n <= 18) {
    await page.locator('.tb-menuitem').nth(n === 15 ? 1 : 0).evaluate(el => el.click());
    if (n >= 16) {
      const label = ['最近打开','导出','选择编码重新打开'][n-16];
      const item = '#vex-menu-file .menu-item.has-sub[data-menu-label="' + label + '"]';
      await click(item);
      await visible(item + '[aria-expanded="true"]');
      await visible('#' + await page.locator(item).getAttribute('aria-controls'));
    }
    return;
  }
  if (n >= 19 && n <= 23) {
    const name = ['rename','delete','about','error','error'][n-19];
    await action('dlg-' + name);
    await visible('#layer-' + name);
    if (n === 23) {
      await click('#err-toggle');
      await visible('#err-detail');
    }
    return;
  }
  if (n >= 29 && n <= 34) {
    await action('mode-git');
    await visible('.git-empty-hero');
    if (n === 29) return;
    await action('git-init');
    await visible('.change-item');
    await page.waitForTimeout(2000);
    if (n === 31 || n === 32) {
      await click('.change-item[data-git-file="' + (n === 31 ? 4 : 0) + '"]');
      await visible(n === 31 ? '.git-diff' : '.git-image-stage.split');
    } else if (n === 33) {
      await click('[data-git-tab="history"]');
      await visible('.commit-main');
    } else if (n === 34) {
      await click('[data-git="branch"]');
      await visible('.tb-branch-pop');
    }
    return;
  }
  switch (n) {
    case 7:
      await click('#vex-appearance-menu > summary');
      return visible('#vex-appearance-menu[open]');
    case 8:
      await page.locator('.rail-item[data-action="preferences"]').click();
      await visible('.vex-settings-host [data-vex-section="appearance"]');
      return click('.vex-settings-host [data-vex-section="appearance"]');
    case 9:
      await click('[data-action="typography"]:not([hidden])');
      return visible('#typography-panel');
    case 10:
      await page.setViewportSize({width,height});
      await page.keyboard.press('F6');
      return visible('.vex-deck .deck-stage article');
    case 11:
      await page.evaluate(() => VexTemplateCenter.open());
      return visible('#layer-templates');
    case 12: case 13:
      await page.keyboard.press('Control+f');
      await visible('#findbar');
      if (n === 13) { await click('#find-mode'); await visible('#replace-row'); }
      return;
    case 24:
      await page.evaluate(() => { VexWorkbench.state.failNextSave = true; VexProto.handleAction('save'); });
      return visible('[data-workflow="retry-save"]');
    case 25: case 26:
      await page.evaluate(() => VexWorkflows.simulateExternal(VexWorkbench.text + '\n\n## 来自外部的补充\n'));
      await visible('[data-workflow="compare"]');
      if (n === 25) { await click('[data-workflow="compare"]'); await visible('.version-comparison'); }
      return;
    case 27: case 28:
      await page.evaluate(() => VexWorkflows.showDrafts([{name:'昨日写作手记.md', text:'# 昨日写作手记\n\n草稿正文。'}]));
      await visible('[data-workflow="recover"]');
      if (n === 28) { await click('[data-workflow="recover"]'); await visible('.workflow-dialog[open]'); }
      return;
    case 35: {
      await page.keyboard.press('F1');
      await visible('.cp-input:focus');
      const query = await page.evaluate(() => VexL.label('导出'));
      await page.locator('.cp-input').fill(query);
      return page.waitForFunction(value => {
        const results = [...document.querySelectorAll('.cp-item .cp-label')];
        return document.querySelector('.cp-input')?.value === value && results.length &&
          results.every(el => el.innerText.toLowerCase().includes(value.toLowerCase()));
      }, query);
    }
    case 36:
      await action('insert-mermaid-picker');
      await visible('.dg-thumb.ready');
      return page.waitForFunction(() => [...document.querySelectorAll('.dg-card:not([hidden]) .dg-thumb')].every(el => el.classList.contains('ready')));
    case 37:
      await action('map-settings');
      return visible('#map-settings');
    case 38:
      await click('.map-node[data-kind="heading"] .map-node-button[title="出发清单"]');
      await visible('#node-inspector #chapter-body-input');
      return page.waitForFunction(() => document.querySelector('#chapter-title-input')?.value === '出发清单');
    case 39:
      await click('.titlebar-document');
      return visible('#document-save-details');
    case 41:
      await page.evaluate(() => document.querySelectorAll('.instant-scroll,.reading-scroll,.source-scroll').forEach(el => el.scrollTo({top:0,left:0,behavior:'instant'})));
      await page.locator('#instant-content p').first().click({button:'right'});
      return visible('.vex-element-menu');
    default: throw new Error('Missing scene ' + n);
  }
}

async function capture(browser, name) {
  const destination = path.join(output, name + '.png');
  fs.rmSync(destination, {force:true});
  const page = await browser.newPage({viewport:{width:width+48,height:height+48}, deviceScaleFactor:scale});
  page.setDefaultTimeout(10000);
  const n = Number(name.slice(0,2));
  try {
    await prepare(page, n);
    await page.waitForTimeout(450);
    await page.evaluate(async () => {
      await document.fonts.ready;
      document.querySelectorAll('.reading-scroll,.instant-scroll,.source-scroll').forEach(el => el.scrollTo({top:0,left:0,behavior:'instant'}));
      document.activeElement?.blur();
    });
    await page.waitForTimeout(160);
    const geometry = await page.evaluate(() => {
      const origin = document.querySelector('.app-window').getBoundingClientRect();
      const boxes = {};
      for (const selector of ['.app-window','.file-row','#instant-content table','#reading-pane h2','#reading-pane table',
        '.menu-flyout','.submenu','.git-right','.git-image-stage','.cp-input','#map-settings','#chapter-title-input',
        '#node-inspector','.vex-element-menu','.dg-picker','#document-save-details']) {
        const el = [...document.querySelectorAll(selector)].find(e=>e.getClientRects().length);
        if (!el) continue;
        const r = el.getBoundingClientRect(), s = getComputedStyle(el);
        boxes[selector] = {x:r.x-origin.x,y:r.y-origin.y,width:r.width,height:r.height,
          font:s.fontSize,line:s.lineHeight,padding:s.padding,radius:s.borderRadius};
      }
      const {theme,palette,typography} = document.documentElement.dataset;
      return {theme,palette,typography,lang:VexL.culture,scale:devicePixelRatio,boxes};
    });
    if (['theme','palette','typography','lang'].some(key=>geometry[key] !== params.get(key)) || geometry.scale !== scale)
      throw Error(JSON.stringify(geometry));
    const state = await page.evaluate(() => ({
      text: VexWorkbench.text,
      offsets: [...document.querySelectorAll('.reading-scroll,.instant-scroll,.source-scroll')].some(el => el.getClientRects().length && (el.scrollTop || el.scrollLeft)),
      dialogs: [...document.querySelectorAll('.win-layer,.workflow-dialog,.dg-picker')].filter(el => el.getClientRects().length).length
    }));
    if (state.offsets || state.dialogs > 1 || state.text.replace(/\r\n/g,'\n') !== (n === 40 ? '' : sample.replace(/\r\n/g,'\n')))
      throw new Error('Unexpected state: ' + JSON.stringify({...state,text:state.text.length}));
    const options = {path:destination, animations:'disabled'};
    const png = n === 10 ? await page.screenshot(options) : await page.locator('.app-window').screenshot(options);
    if (png.readUInt32BE(16) !== width*scale || png.readUInt32BE(20) !== height*scale)
      throw Error('Unexpected image dimensions ' + png.readUInt32BE(16) + 'x' + png.readUInt32BE(20));
    fs.writeFileSync(destination+'.json',JSON.stringify(geometry));
    console.log('CAPTURED ' + name);
  } finally {
    await page.close();
  }
}

(async () => {
  fs.mkdirSync(output, {recursive:true});
  const browser = await chromium.launch({headless:true, ...(process.env.VEX_BROWSER_CHANNEL ? {channel:process.env.VEX_BROWSER_CHANNEL} : {})});
  try {
    const requested = process.argv.slice(3);
    const pending = requested.length ? scenes.filter(name => requested.includes(name) || requested.includes(name.slice(0,2))) : [...scenes];
    if (!pending.length) throw new Error('Unknown scene');
    const failed = [];
    async function worker() {
      while (pending.length) {
        const name = pending.shift();
        try { await capture(browser, name); }
        catch (error) { console.error(name, error.message); failed.push(name); }
      }
    }
    await Promise.all([worker(),worker(),worker()]);
    if (failed.length) throw new Error('Failed scenes: ' + failed.join(', '));
  } finally {
    await browser.close();
  }
})().catch(error => { console.error(error); process.exit(1); });
