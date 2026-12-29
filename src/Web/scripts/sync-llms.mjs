import fs from 'node:fs';
import path from 'node:path';
import { fileURLToPath } from 'node:url';

const ROOT = path.resolve(path.dirname(fileURLToPath(import.meta.url)), '..');

const content = JSON.parse(fs.readFileSync(path.join(ROOT, 'src/data/content.json'), 'utf8'));
const srcRoot = path.resolve(ROOT, content.source.repoPath);

function readRel(rel) {
  const full = path.join(srcRoot, rel);
  if (!fs.existsSync(full)) return null;
  return fs.readFileSync(full, 'utf8').replace(/^\uFEFF/, '').replace(/\r\n/g, '\n').trim();
}

const docs = [];
for (const rel of content.docs.order) {
  const text = readRel(rel);
  if (text === null) continue;
  const title = content.docs.titles[rel] || path.basename(rel).replace(/\.md$/, '');
  docs.push({ rel, title, text });
}
for (const rel of ['docs/CLI.md', 'docs/MCP接口.md']) {
  const text = readRel(rel);
  if (text !== null) docs.push({ rel, title: rel === 'docs/CLI.md' ? 'CLI reference' : 'MCP interface contract', text });
}
const sampleDir = path.join(srcRoot, 'docs/bundle/samples');
if (fs.existsSync(sampleDir)) {
  for (const name of fs.readdirSync(sampleDir).filter(f => f.endsWith('.md')).sort()) {
    const text = readRel('docs/bundle/samples/' + name);
    if (text !== null) docs.push({ rel: 'docs/bundle/samples/' + name, title: name.replace(/\.md$/, ''), text });
  }
  const quick = readRel('docs/bundle/快速开始.md');
  if (quick !== null) docs.splice(1, 0, { rel: 'docs/bundle/快速开始.md', title: '快速开始', text: quick });
}
const changelogRel = content.source.changelog;
const changelog = readRel(changelogRel);

let full = `# Vex\n\n> 维刻 Vex——本地优先的 Markdown 写作空间:即时编辑、阅读、思维导图、Git、导出与本机 MCP/CLI,面向 AI 可编程。\n\n`;
for (const doc of docs) {
  full += `## ${doc.title}(${doc.rel})\n\n${doc.text}\n\n`;
}
if (changelog) full += `## 更新日志(${changelogRel})\n\n${changelog}\n`;
fs.writeFileSync(path.join(ROOT, 'public/llms-full.txt'), full, 'utf8');

let index = `# Vex\n\n> 维刻 Vex——本地优先的 Markdown 写作空间:即时编辑、阅读、思维导图、Git、导出与本机 MCP/CLI,面向 AI 可编程。桌面端内置 MCP 服务(34 个工具),发布包附带 vex CLI。\n\n`;
index += `## 文档\n\n`;
for (const doc of docs) {
  index += `- [${doc.title}](https://github.com/dotnet9/Vex/blob/main/${doc.rel}):${path.basename(doc.rel)}\n`;
}
index += `- [完整文档(llms-full.txt)](/llms-full.txt):上述全部文档全文\n`;
index += `\n## 自动化入口\n\n- MCP 服务:应用内设置 → MCP 启用后,端点 http://127.0.0.1:17891/mcp/(Bearer 令牌),34 个工具读写当前文档与 Git\n- CLI:发布包 cli 目录的 vex 命令(git/convert/export/wechat/new/open)\n- Agent Skill:仓库 .agents/skills/vex-automation/SKILL.md\n`;
fs.writeFileSync(path.join(ROOT, 'public/llms.txt'), index, 'utf8');
console.log('llms.txt + llms-full.txt generated (' + docs.length + ' docs, ' + full.length + ' chars)');
