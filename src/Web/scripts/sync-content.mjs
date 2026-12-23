   
                                            
                                              
  
                          
                                                  
                                                       
                                                              
                                                                       
                                                     
                                                               
   
import fs from 'node:fs';
import path from 'node:path';
import { execFileSync } from 'node:child_process';
import { fileURLToPath } from 'node:url';
import { renderMarkdown } from './lib/markdown.mjs';
import { parseChangelog } from './lib/changelog.mjs';

const ROOT = path.resolve(path.dirname(fileURLToPath(import.meta.url)), '..');
const CONTENT = JSON.parse(fs.readFileSync(path.join(ROOT, 'src/data/content.json'), 'utf8'));
const SRC = CONTENT.source;
const MD_RE = /\.(md|markdown)$/i;
                                                    
const ASSET_RE = /\.(png|jpe?g|gif|webp|svg|avif|ico|bmp|zip)$/i;
                                          
const ROOT_FILES = new Set(['LICENSE', 'NOTICE', 'CHANGELOG', 'README', 'CONTRIBUTING', 'SECURITY', 'AUTHORS']);

const warnings = [];
const warn = (msg) => {
  warnings.push(msg);
  console.log(`  警告：${msg}`);
};

const walk = (dir, out = []) => {
  for (const e of fs.readdirSync(dir, { withFileTypes: true })) {
    if (e.name === '.git') continue;
    const full = path.join(dir, e.name);
    if (e.isDirectory()) walk(full, out);
    else out.push(full);
  }
  return out;
};

const norm = (p) => p.split(path.sep).join('/');

function gitLastDate(repoDir) {
  try {
    return execFileSync('git', ['-C', repoDir, 'log', '-1', '--format=%cs'], { encoding: 'utf8' }).trim();
  } catch {
    return null;
  }
}

function sourceRoot() {
  return path.resolve(ROOT, SRC.repoPath);
}

   
                                         
                                           
                                     
                                              
   
function groupOf(ns) {
  const rules = CONTENT.docs.groupRules;
  const depth = ns.split('/').length - 1;
  if (rules.use.alwaysUse.includes(ns)) return 'use';
  if (depth >= (rules.dev.depthAtLeast ?? 1)) return 'dev';
  if (depth <= (rules.use.depth ?? 0)) return 'use';
  return null;
}

                                               
function orderIndex(ns) {
  const i = CONTENT.docs.order.indexOf(ns);
  return i < 0 ? Number.MAX_SAFE_INTEGER : i;
}

                               
function toSiteNs(repoPath) {
  const clean = repoPath.replace(/^\.\//, '');
  const root = SRC.docRoots[0];
  if (clean === root) return '';
  if (clean.startsWith(root + '/')) return clean.slice(root.length + 1);
  return clean;
}

                                   
const docUrl = (ns, anchor = '') => {
  const noExt = ns.replace(MD_RE, '');
  const isIndex = noExt === CONTENT.docs.overview.replace(MD_RE, '') || /^(readme|index)$/i.test(noExt);
  const tail = isIndex ? '' : noExt.split('/').map(encodeURIComponent).join('/') + '/';
  return `/docs/${tail}${anchor ? `#${anchor}` : ''}`;
};
                                            
function repoUrl(repoRelative) {
  const clean = repoRelative.replace(/^(\.\.?\/)+/, '').replace(/\/+$/, '');
  if (!clean) return `${SRC.repo}/tree/HEAD/${SRC.docRoots[0]}`;
  const base = clean.split('/').pop() ?? '';
  const isFile = /\.[a-z0-9]+$/i.test(base) || base.startsWith('.') || ROOT_FILES.has(base);
  return `${SRC.repo}/${isFile ? 'blob' : 'tree'}/HEAD/${clean.split('/').map(encodeURIComponent).join('/')}`;
}

                                                 
function makeRewriter(sets, repoDir) {
  const rewrite = (href) => {
    if (/^(https?:|mailto:|#|data:|\/\/)/i.test(href)) return href;
    const [target, anchor = ''] = href.split('#');
    if (!target) return href;
                                               
    const repoRelative = path.posix
      .normalize(path.posix.join(repoDir, target.replace(/\\/g, '/')))
      .replace(/^(\.\.?\/)+/, '');
    const siteNs = toSiteNs(repoRelative);
    const anchorPart = anchor ? `#${anchor}` : '';

    if (/changelog\.md$/i.test(siteNs)) return `/changelog/${anchorPart}`;
    if (sets.md.has(siteNs)) return docUrl(siteNs, anchor);
    if (sets.asset.has(siteNs)) {
      return `/assets/${SRC.slug}/${siteNs.split('/').map(encodeURIComponent).join('/')}`;
    }
                                         
    if (!siteNs.includes('/')) {
      const base = siteNs.toLowerCase();
      const mdHit = sets.mdByBase.get(base);
      if (mdHit) return docUrl(mdHit, anchor);
      const assetHit = sets.assetByBase.get(base);
      if (assetHit) {
        return `/assets/${SRC.slug}/${assetHit.split('/').map(encodeURIComponent).join('/')}`;
      }
    }
    return repoUrl(repoRelative);
  };
  return (text) =>
    text
                             
      .replace(/(\]\()([^)\s]+)((?:\s+"[^"]*")?\))/g, (m, pre, href, post) => pre + rewrite(href) + post)
                                                          
      .replace(/(<(?:img|a)\b[^>]*?(?:src|href)=)(["'])([^"']+)\2/gi, (m, pre, q, href) => pre + q + rewrite(href) + q);
}

                                           
function copyDesign(srcRoot) {
  const from = path.join(srcRoot, 'design');
  const to = path.join(ROOT, 'public', 'design');
  fs.rmSync(to, { recursive: true, force: true });
  if (!fs.existsSync(from)) {
    console.log('  跳过设计原型：源目录不存在 design/');
    return false;
  }
  fs.mkdirSync(to, { recursive: true });
  const skip = new Set(['scripts', 'tests', 'README.md']);
  for (const e of fs.readdirSync(from, { withFileTypes: true })) {
    if (skip.has(e.name)) continue;
    fs.cpSync(path.join(from, e.name), path.join(to, e.name), { recursive: true });
  }
                                                 
  const fontDir = path.join(srcRoot, 'apps/vex/assets/fonts');
  const fontCss = path.join(to, 'assets/fonts.css');
  if (fs.existsSync(fontCss) && fs.existsSync(fontDir)) {
    fs.mkdirSync(path.join(to, 'apps-fonts'), { recursive: true });
    for (const f of fs.readdirSync(fontDir)) {
      if (f.toLowerCase().endsWith('.ttf')) {
        fs.copyFileSync(path.join(fontDir, f), path.join(to, 'apps-fonts', f));
      }
    }
    fs.writeFileSync(
      fontCss,
      fs
        .readFileSync(fontCss, 'utf8')
        .replace(/\.\.\/\.\.\/apps\/vex\/assets\/fonts\//g, '../apps-fonts/'),
    );
  }
  const back = `<a href="/" style="position:fixed;left:14px;bottom:14px;z-index:99999;padding:6px 13px;border-radius:999px;background:#24766b;color:#fff;font:12px/1.7 system-ui,sans-serif;text-decoration:none;box-shadow:0 4px 14px rgba(0,0,0,.18)">← 返回维刻官网</a>`;
  for (const f of fs.readdirSync(to)) {
    const p = path.join(to, f);
    if (!f.endsWith('.html') || !fs.statSync(p).isFile()) continue;
    const html = fs.readFileSync(p, 'utf8');
    if (!/<\/body>/i.test(html) || html.includes('返回维刻官网')) continue;
    fs.writeFileSync(p, html.replace(/<\/body>/i, `${back}\n</body>`));
  }
  return true;
}

function main() {
  console.log(`== ${SRC.slug} ==`);
  const srcRoot = sourceRoot();
  if (!fs.existsSync(srcRoot)) {
    console.error(`源目录不存在：${srcRoot}`);
    process.exitCode = 1;
    return;
  }

                                    
  const mdFiles = [];
  const assetFiles = [];
  const excludes = (CONTENT.docs.exclude ?? []).map((p) => p.replace(/\/$/, ''));
  const pushEntry = (abs) => {
    const repoPath = norm(path.relative(srcRoot, abs));
    const ns = toSiteNs(repoPath);
    if (!ns) return;
    if (excludes.some((x) => ns === x || ns.startsWith(x + '/'))) return;
    (MD_RE.test(ns) ? mdFiles : ASSET_RE.test(ns) ? assetFiles : []).push({ ns, abs, repoPath });
  };
  for (const root of SRC.docRoots) {
    const abs = path.join(srcRoot, root);
    if (!fs.existsSync(abs)) {
      warn(`文档根目录不存在：${root}`);
      continue;
    }
    for (const f of walk(abs)) pushEntry(f);
  }
  for (const extra of SRC.extraDocs) {
    const abs = path.join(srcRoot, extra);
    if (!fs.existsSync(abs)) {
      warn(`补充文档不存在：${extra}`);
      continue;
    }
    pushEntry(abs);
  }

                                 
  const assetSet = new Set(assetFiles.map((a) => a.ns));
  const assetByBase = new Map(assetFiles.map((a) => [a.ns.split('/').pop().toLowerCase(), a.ns]));
  const assetDest = path.join(ROOT, 'public', 'assets', SRC.slug);
  fs.rmSync(assetDest, { recursive: true, force: true });
  for (const a of assetFiles) {
    const dest = path.join(assetDest, a.ns);
    fs.mkdirSync(path.dirname(dest), { recursive: true });
    fs.copyFileSync(a.abs, dest);
  }

                           
  const mdSet = new Set(mdFiles.map((m) => m.ns));
  const mdByBase = new Map(mdFiles.map((m) => [m.ns.split('/').pop().toLowerCase(), m.ns]));
  const lastDate = gitLastDate(srcRoot);
  const titles = CONTENT.docs.titles ?? {};
  const pages = [];
  for (const m of mdFiles) {
    const raw = fs.readFileSync(m.abs, 'utf8');
    const repoDir = path.posix.dirname(m.repoPath);
    const rewritten = makeRewriter({ md: mdSet, mdByBase, asset: assetSet, assetByBase }, repoDir === '.' ? '' : repoDir)(raw);
    const { html, toc, title, excerpt } = renderMarkdown(rewritten);
    const group = groupOf(m.ns) ?? 'use';
    const noExt = m.ns.replace(MD_RE, '');
    const isOverview = noExt === CONTENT.docs.overview.replace(MD_RE, '');
    pages.push({
      path: isOverview ? '' : noExt,
      title: titles[m.ns] ?? title,
      excerpt,
      html,
      toc,
      group,
      order: orderIndex(m.ns),
      sourcePath: m.repoPath,
    });
  }
  fs.mkdirSync(path.join(ROOT, 'src/generated/docs'), { recursive: true });
  fs.writeFileSync(
    path.join(ROOT, 'src/generated/docs', `${SRC.slug}.json`),
    JSON.stringify({ pages, updatedAt: lastDate }, null, 1),
  );

                                
  const clAbs = path.join(srcRoot, SRC.changelog);
  let changelog = { source: null, updatedAt: null, entries: [] };
  if (fs.existsSync(clAbs)) {
    const raw = fs.readFileSync(clAbs, 'utf8').replace(/^\s*#\s+[^\n]*\n+/, '');
    changelog = { source: SRC.changelog, updatedAt: lastDate, entries: parseChangelog(raw) };
  } else {
    warn(`更新日志不存在：${SRC.changelog}`);
  }
  fs.mkdirSync(path.join(ROOT, 'src/generated/changelog'), { recursive: true });
  fs.writeFileSync(
    path.join(ROOT, 'src/generated/changelog', `${SRC.slug}.json`),
    JSON.stringify(changelog, null, 1),
  );

            
  fs.mkdirSync(path.join(ROOT, 'public/logos'), { recursive: true });
  let logo = null;
  for (const name of SRC.logo) {
    const abs = path.join(srcRoot, name);
    if (fs.existsSync(abs)) {
      logo = `${SRC.slug}${path.extname(name)}`;
      fs.copyFileSync(abs, path.join(ROOT, 'public/logos', logo));
      break;
    }
  }
  if (!logo) warn('未找到 logo.svg / logo.png / logo.ico');

            
  const design = copyDesign(srcRoot);

  fs.writeFileSync(
    path.join(ROOT, 'src/generated/sync.json'),
    JSON.stringify(
      {
        mode: 'local',
        generatedAt: new Date().toISOString(),
        updatedAt: lastDate,
        docs: pages.length,
        changelog: changelog.entries.length,
        assets: assetFiles.length,
        design,
        logo,
        warnings,
      },
      null,
      2,
    ),
  );
  console.log(
    `  文档 ${pages.length} 页 · 日志 ${changelog.entries.length} 条 · 资源 ${assetFiles.length} 个 · 原型 ${design ? '已同步' : '未同步'} · 警告 ${warnings.length}`,
  );
}

main();
