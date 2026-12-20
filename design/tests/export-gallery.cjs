                                                                     
                                                                      
                                                                  
const { chromium } = require('playwright');
const OUT = process.env.VEX_GALLERY_DIR || require('node:path').resolve(__dirname, '../../src/Vex/Assets/MermaidGallery');

(async () => {
  const browser = await chromium.launch();
  const page = await browser.newPage({ viewport: { width: 1280, height: 1000 }, deviceScaleFactor: 2 });
  await page.goto('http://127.0.0.1:4319/design/Vex.html?preview=1', { waitUntil: 'networkidle' });
  await page.waitForTimeout(2000);

                                                                            
  await page.evaluate(() => {
    mermaid.initialize({
      startOnLoad: false,
      securityLevel: 'loose',
      theme: 'default',
      fontFamily: '"Segoe UI", "Microsoft YaHei UI", sans-serif',
      flowchart: { htmlLabels: false },
      sequence: { mirrorActors: false },
    });
  });

  const items = await page.evaluate(() => (window.VexMermaid ? VexMermaid.items.map(i => ({ key: i.key, source: i.source })) : []));
  let count = 0;
  for (const item of items) {
    const svg = await page.evaluate(async ({ key, source }) => {
      const { svg: raw } = await mermaid.render('exp-' + key, source);
      const host = document.createElement('div');
      host.style.display = 'none';
      host.innerHTML = raw;
      document.body.appendChild(host);                           
      const styleEl = host.querySelector('style');
                                                               
      if (styleEl && styleEl.sheet) {
        for (const rule of styleEl.sheet.cssRules) {
          if (!rule.selectorText || !rule.style || !rule.selectorText.includes('.') || rule.selectorText.includes('@')) continue;
          const props = [];
          for (const prop of rule.style) {
            if (!['fill', 'stroke', 'color'].includes(prop)) continue;
            const value = rule.style.getPropertyValue(prop).trim();
            if (value) props.push([prop, value]);
          }
          if (!props.length) continue;
          let targets;
          try { targets = host.querySelectorAll(rule.selectorText); } catch { continue; }
          for (const target of targets) {
            let inline = '';
            for (const [name, value] of props) inline += name + ':' + value + ';';
            target.setAttribute('style', (target.getAttribute('style') || '') + ';' + inline);
          }
        }
      }
                                                                                      
      host.querySelectorAll('foreignObject').forEach(fo => {
        const label = (fo.querySelector('div')?.textContent || '').trim();
        const width = parseFloat(fo.getAttribute('width') || '0');
        const height = parseFloat(fo.getAttribute('height') || '0');
        const colorMatch = (fo.closest('g')?.getAttribute('style') || '').match(/color:\s*([^;]+)/);
        const color = colorMatch ? colorMatch[1].trim() : 'rgb(51, 51, 51)';
        const text = document.createElementNS('http://www.w3.org/2000/svg', 'text');
        text.setAttribute('x', (width / 2).toFixed(1));
        text.setAttribute('y', (height / 2 + 5).toFixed(1));
        text.setAttribute('text-anchor', 'middle');
        text.setAttribute('fill', color);
        text.setAttribute('font-size', '14');
        text.setAttribute('font-family', '"Segoe UI", "Microsoft YaHei UI", sans-serif');
        text.textContent = label;
        fo.replaceWith(text);
      });
                                             
      styleEl?.remove();
      let result = host.innerHTML;
      if (!/<svg[^>]*xmlns=/.test(result)) result = result.replace('<svg', '<svg xmlns="http://www.w3.org/2000/svg"');
      host.remove();
      return result;
    }, item);

    const fs = require('node:fs');
    fs.writeFileSync(OUT + '/' + item.key + '.svg', svg, 'utf8');
    count++;
    console.log('svg:', item.key, svg.length);
  }
  await browser.close();
  console.log('exported:', count, 'svgs to', OUT);
  process.exit(count === 24 ? 0 : 1);
})();
