# design 原型目录

桌面与三平台安装原型，是 Vex 界面与交互的唯一样式事实源：原生实现（AwAUI 线）由这里的令牌、配色、排版和动作表反向同步。

## 打开方式

```powershell
node design/scripts/preview.cjs    # http://127.0.0.1:4317/design/
node design/scripts/verify.cjs     # 静态检查：脚本可解析、引用文件存在、生成物与 docs 一致
```

直接双击 `Vex.html` 也可离线浏览，但需先 `node design/scripts/sync.cjs` 生成 `assets/prototype/project-info.js` 与 `assets/generated/documents-data.js`。

## 维护纪律（改 docs 后必读）

- **修改 `docs-bundle/更新日志.md`、`docs-bundle/鸣谢.md` 或版本号后，必须依次运行**
  `node design/scripts/sync.cjs`（重生成原型副本）→ `node design/scripts/verify.cjs`（门禁）；
  安装器内嵌另运行 `python scripts/installer/embed_changelog.py --regen` + 无参校验。
  三者数据源相同，漏跑任何一步都会在 CI 或安装器里出现逐字不一致（质量门禁同时校验版本与日志首节一致）。
- **条目标签白名单**（verify.cjs 逐行审计）：`✨[新增]`、`⚡[优化]`、`🐛[修复]`、
  `✅[验证]`、`😄[新增]`、`🔨[优化]`、`❌[删除]`。没有 `[功能]` 档——版本递增的
  "功能"分类只属于版本脚本的提交标题口径，不进日志条目。
- **行尾陷阱**：本仓 docs 为 CRLF。用脚本往文件里插行时，锚点定位到换行符前插入会造出
  混合行尾（verify 只归一 LF，孤立 CR 会残留成 diff）。插入后整文件归一一次行尾，
  或插入前后各跑一次 verify。

## 结构

| 位置 | 内容 |
| --- | --- |
| `*.html` | 页面：`Vex.html` 工作台、`Appearance.html` 外观、`Vex-Installer-*.html` 三平台安装、`Third-Party-Licenses.html` 许可 |
| `assets/prototype/` | 跨页共享：令牌、字体、密度、配色与排版目录、桌面资源清单、生成器消费的 `palette-rules.js` |
| `assets/workbench/` | 仅 `Vex.html` 使用：编辑器、图表、导图、引导、对话框、工作区外壳等 |
| `assets/installer/` | 仅安装页使用：`installer.css` / `installer-windows.css` / `installer.js` |
| `assets/generated/` | 由脚本产出，禁止手写：`documents-data.js`、`palette-rules-data.js` |
| `assets/vendor/` `assets/fonts/` | 第三方字节原样保留，不参与批量格式化 |
| `scripts/` | 生成与服务：`sync.cjs`、`palette-rules.cjs`、`preview.cjs`、`verify.cjs` |
| `tests/` | Playwright 检查与截图：`browser-*.cjs`、`capture-parity.cjs`、`snapshot-styles.cjs` |

`assets/vendor/**` 与 `assets/fonts/**` 在 `design/.gitattributes` 中关闭了换行与空白处理；其余文本按仓库 `core.autocrlf` 走 CRLF，生成器读取源文档时会统一把 `\r\n`/`\r` 归一为 `\n`，避免提交内容随 checkout 抖动。

## 测试脚本

浏览器脚本需要 Playwright。本机没有全局安装时，在 `design/tests` 目录安装依赖：

```powershell
npm ci --prefix design/tests   # 仓内锁定 playwright 版本，不借用其他仓库
$env:VEX_PREVIEW_URL = 'http://127.0.0.1:4317/design/'   # 可省，默认即此
$env:VEX_CAPTURE_DIR = Join-Path ([IO.Path]::GetTempPath()) 'vex-learning/prototype'  # 显式指定截图目录
node design/tests/browser-resource-review.cjs
node design/tests/browser-workspace-chrome.cjs
node design/tests/browser-design-principles.cjs
node design/tests/browser-mermaid.cjs
node design/tests/probe-desktop-review.cjs
node design/tests/probe-map-appearance.cjs
node design/tests/capture-parity.cjs artifacts/prototype-parity
node design/tests/snapshot-styles.cjs artifacts/styles-snapshot.json
```

`snapshot-styles.cjs` 按元素路径与计算样式建多重集，改动 CSS 或 HTML 前后各跑一次即可证明零视觉回归。完整验收口径见 [docs/视觉还原与交互验收计划](../docs/视觉还原与交互验收计划.md)，文档索引与编制规范见 [docs/README](../docs/README.md)。

## 配色应用范围四规则（评审口径）

1. **accent 触达 = 可交互与选中态**。按钮/链接/焦点环/选中底/光标可以；正文、图标常态、标题栏、分隔线不可以。判断口诀：色相只出现在“能点、正被选”的地方。
2. **纸面允许带色相、铬面保持中性**。`--paper` 随色板微染（indigo 偏冷、amber 偏暖）营造氛围；`--surface/--panel/--sidebar` 等铬面永远中性灰白，不随色板带彩。
3. **状态色与色板解耦**。danger/success/warning/info 及其淡底全色板同值（红绿黄橙不跟 accent 走）；Git 面板等新增状态语义必须复用这套，不得新造色。
4. **三处明确解耦清单**：代码高亮只跟明暗主题（LightPlus/DarkPlus 二选，不跟 accent）；导图与图表系列色从 accent 派生序列（`CodeWFMindViewDefaultPalette` 注入点）；遮罩走前景墨色派生（`vex-scrim` = fg 26%/46%），不手写色值。

## 平台差异（`body[data-platform]`）

`preview.js` 按 URL `?platform=` 写入 `body[data-platform]`（缺省 windows）。平台差异只允许出现在这一挂点下：

- **macOS**（权威规则在 `assets/prototype/prototype.css` 末层）：
  - 红绿灯居左：`.caption-btns` 移到标题栏最前（左内距 13px、12px 圆钮、gap 7px，系统色 `#ff5f57/#febc2e/#28c840`，悬停显示 ×/−/⤢ 符号）；原生实现使用系统红绿灯，原型中的圆点为其示意。
  - 窗内菜单（`.tb-menu`）隐藏：菜单由 macOS 系统菜单栏承载（App 菜单含关于/设置/退出，另有文件/编辑/视图/Git/帮助）。
  - 品牌（`.brand`）隐藏：红绿灯占位左上角。
  - 快捷键标签 `Ctrl+` 显示为 `⌘`（`workbench.js platformShortcutLabels`）。
  - 外观/语言/大纲三个应用功能钮保留右侧——它们不是窗口控制。
- **windows / linux**：自绘标题栏（logo + 窗内菜单 + 右侧 −/□/×），无变体规则。
