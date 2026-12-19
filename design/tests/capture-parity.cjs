                                                             
                                     
                                                          
                                                                                                  
   
const fs = require('node:fs');
const path = require('node:path');
const {chromium} = require('playwright');
const base = process.env.VEX_PREVIEW_URL || 'http://127.0.0.1:4317/design/';
const output = path.resolve(process.argv[2] || path.join(__dirname, '../../artifacts/prototype-parity'));
fs.mkdirSync(output, {recursive:true});

const SAMPLE = fs.readFileSync(path.join(__dirname, 'fixtures/parity-sample.md'), 'utf8');

(async () => {
  const browser = await chromium.launch({headless:true, ...(process.env.VEX_BROWSER_CHANNEL ? {channel:process.env.VEX_BROWSER_CHANNEL} : {})});
  const page = await browser.newPage({viewport:{width:1488, height:948}, deviceScaleFactor:1});
  await page.goto(base + 'Vex.html?preview=1&lang=zh-CN&theme=light&palette=indigo&typography=Simple', {waitUntil:'domcontentloaded'});
  await page.waitForFunction(() => window.VexWorkspace && window.VexChapters);
  await page.waitForTimeout(400);
                        
  await page.evaluate(text => { if (window.VexWorkbench && VexWorkbench.applyText) VexWorkbench.applyText(text); }, SAMPLE);
                                          
  await page.evaluate(() => VexWorkbench.setFollow(false));
                                     
  await page.evaluate(() => {
    if (document.querySelector('#file-list .file-directory')) document.querySelector('#files-toggle').click();
    document.querySelector('.files-sort-menu [data-sort-key="name-asc"]').click();
  });

                                                
  const layoutMenu = async key => {
    await page.evaluate(() => { const more = document.querySelector('#workspace-layout'); if (more && document.querySelector('#workspace-layout-menu[hidden]')) more.click(); });
    await page.waitForTimeout(200);
    await page.evaluate(k => { const item = document.querySelector('#workspace-layout-menu [data-layout="' + k + '"]'); if (item) item.click(); }, key);
    await page.waitForTimeout(450);
  };
  const segment = async key => {
    await page.evaluate(k => { const link = document.querySelector('.workspace-tabs [data-view-link="' + k + '"]'); if (link) link.click(); }, key);
    await page.waitForTimeout(450);
  };
  const shot = async name => {
    await page.waitForTimeout(350);
    await page.evaluate(() => document.querySelectorAll('.reading-scroll,.instant-scroll,.source-scroll').forEach(el => el.scrollTo({top:0, left:0, behavior:'instant'})));
                                          
    await page.evaluate(() => document.activeElement && document.activeElement.blur());
    await page.waitForTimeout(120);
    const offsets = await page.evaluate(() => Array.from(document.querySelectorAll('.reading-scroll,.instant-scroll,.source-scroll'))
      .filter(el => el.getClientRects().length).map(el => ({name:el.className, top:el.scrollTop, left:el.scrollLeft})));
    if (offsets.some(el => el.top !== 0 || el.left !== 0)) throw new Error('Capture must start at document origin: ' + JSON.stringify(offsets));
                                                    
    await page.locator('.app-window').screenshot({path:path.join(output, name + '.png')});
    console.log('CAPTURED ' + name);
  };

  await layoutMenu('instant');        await shot('01-instant');
  await page.keyboard.press('Control+f');
  await shot('12-find');
  await page.locator('#find-mode').click();
  await page.mouse.move(0, 0);
  await shot('13-replace');
  await page.keyboard.press('Escape');
  await page.evaluate(() => window.VexTemplateCenter.open());
  await shot('11-templates');
  await page.evaluate(() => document.querySelector('#layer-templates [data-close]').click());
  await layoutMenu('source');         await shot('02-source');
  await segment('read');              await shot('03-read');
  await segment('map');               await shot('04-map');
  await layoutMenu('source-render');  await shot('05-source-render');
  await layoutMenu('three');          await shot('06-three');

  await layoutMenu('instant');
  await page.evaluate(() => document.querySelectorAll('.tb-menuitem')[0].click());
  await shot('14-file-menu');
  await page.evaluate(() => document.querySelectorAll('.tb-menuitem')[1].click());
  await shot('15-view-menu');
  await page.keyboard.press('Escape');
  await page.mouse.move(0, 0);
                       
  await layoutMenu('instant');
  await page.evaluate(() => document.querySelector('#vex-appearance-menu > summary').click());
  await shot('07-appearance-menu');
                           
  await page.evaluate(() => document.querySelector('#vex-appearance-menu > summary').click());
  await page.locator('.rail-item[data-action="preferences"]').click();
  await page.waitForTimeout(600);
  await page.evaluate(() => { const nav = document.querySelector('.vex-settings-host [data-vex-section="appearance"]'); if (nav) nav.click(); });
  await shot('08-preferences');
                          
  await page.keyboard.press('Escape');
  await page.waitForTimeout(300);
  await page.evaluate(() => { const trigger = document.querySelector('[data-action="typography"]:not([hidden])'); if (trigger) trigger.click(); });
  await shot('09-typography-gallery');
                                                                       
  await page.keyboard.press('Escape');
  await page.waitForTimeout(300);
                                                     
  await page.setViewportSize({width:1440, height:900});
  await page.keyboard.press('F6');
  await page.waitForTimeout(600);
                                                              
                                     
  const deckSize = await page.evaluate(() => ({width:innerWidth, height:innerHeight}));
  if (deckSize.width !== 1440 || deckSize.height !== 900) throw new Error('Invalid presentation viewport: ' + JSON.stringify(deckSize));
  await page.waitForTimeout(400);
  await page.evaluate(() => document.activeElement && document.activeElement.blur());
  await page.waitForTimeout(120);
  await page.screenshot({path:path.join(output, '10-presentation.png')});
  console.log('CAPTURED 10-presentation');
  await browser.close();
})().catch(error => { console.error(error); process.exit(1); });
