# Vex · 维刻

写下想法，看见脉络。

Vex 是基于 .NET 与 Avalonia 的桌面 Markdown 编辑器，支持 **Windows、Linux、macOS**，围绕本地文件提供即时编辑、源码、阅读、章节导图、导出与本机 MCP 协作。

官网：[vex.codewf.com](https://vex.codewf.com/) · 出品：[码坊 CodeWF](https://codewf.com) · 当前版本：**2.4.2.0**

![Vex 桌面工作区](docs/图片/主界面.png)

## 下载

从 [GitHub Releases](https://github.com/dotnet9/Vex/releases/latest) 下载安装包及对应 SHA256：Windows x64 EXE、Linux x64/arm64 DEB、macOS x64/arm64 DMG。

## 功能

- 即时编辑、源码、阅读与章节导图，八种固定布局共享当前文档。
- 本地文件与文件夹、最近记录、大纲、查找替换、自动保存和异常退出草稿恢复；剪贴板贴图（文件复制与截图落盘 assets）与窗口位置记忆。
- Markdown、HTML、PDF、PNG、Word 导出，微信公众号、知乎、稀土掘金复制。
- 九套界面配色、十三套正文排版，支持浅色、深色、跟随系统及四种界面语言。
- 文件夹与大纲折叠、布局、导航和编辑偏好持久化；保存失败、外部变更与恢复草稿有独立保护流程。
- 本机 MCP 服务提供 34 个工具（含 Git 面板五件），支持访问范围、修改确认、审计和 stdio 桥接。

源码与即时编辑提供选区字号、前景色和背景色，样式以 Markdown 中的行内标记保存。Mermaid 支持 33 类图表，单击即可在图表上方编辑源码，点击正文后提交并收起。单阅读正文会随窗口扩展，最大可达当前显示器宽度的一半。

应用能力与验证边界见 [快速开始](docs/快速开始.md) 和 [验收记录](docs/验收与已知限制.md)。

## 界面

以下 PNG 与 GIF 采集于 2026-11-08 的本地验收构建（采集时版本元数据 1.21.1.1，CodeWF.Avalonia 12.1.5.2 / Toolkit 1.1.6）。素材来自真实 Avalonia 控件，GIF 是连续交互帧；所示菜单与阅读大纲修复纳入 1.21.1.2，安装包及发布状态以对应 GitHub Release 为准。更多操作见[快速开始](docs/快速开始.md)，采集与验证边界见[截图说明](docs/图片/截图说明.md)。

### 从写作到阅读

即时编辑、源码与阅读对照、单阅读和导图在同一工作区切换：

![四种视图的实际切换](docs/图片/四视图切换.gif)

### 大纲与阅读位置

点击章节定位；继续滚动阅读时，大纲更新当前章节。同一个节点可以重复激活，也支持 Enter / Space。阅读跟随只更新状态，不抢正文焦点；此处演示的是阅读预览视口。

![点击大纲定位并随阅读位置更新当前章节](docs/图片/大纲导航与阅读跟随.gif)

### 外观切换

界面配色与明暗模式即时切换，正文排版可独立选择：

![真实界面的配色和明暗切换](docs/图片/外观切换.gif)

| 源码与阅读对照 | 文档导图 |
| --- | --- |
| ![源码与阅读共用同一份 Markdown](docs/图片/源码对照.png) | ![根据文档标题生成的章节导图](docs/图片/思维导图.png) |

| 配色与外观 | 正文排版 |
| --- | --- |
| ![浅深色模式与九套界面配色](docs/图片/外观与配色.png) | ![十三套正文排版与渲染密度](docs/图片/正文排版.png) |

## 原型与文档

桌面及三平台安装原型在 [design](design/index.html)，应用已接入 9 套配色、13 套正文排版及对应工作区交互。运行 `node design/scripts/preview.cjs` 后打开 http://127.0.0.1:4317/design/ 。视觉对照和跨平台验证范围见验收文档。

- [仓库学习入口](docs/仓库学习文档.md)
- [需求文档](docs/需求文档.md) · [概要设计](docs/概要设计.md) · [详细设计](docs/详细设计.md)
- [原型与资源](docs/原型与资源.md) · [Markdown 示例](docs/Markdown功能示例.md)
- [开发与验证](docs/开发与验证.md) · [发布流程](docs/安装与发布.md)
- [MCP 使用与接口](docs/MCP接口.md) · [更新日志](docs/更新日志.md) · [鸣谢](docs/鸣谢.md)

## 运行

~~~powershell
# 默认消费正式 NuGet 包；按 global.json 安装对应 .NET 11 RC SDK。
$vexWorkRoot = 'D:/github/temp_files/vex-dev'
dotnet restore Vex.slnx "-p:ArtifactsPath=$vexWorkRoot/artifacts"
dotnet build Vex.slnx --no-restore -v:minimal "-p:ArtifactsPath=$vexWorkRoot/artifacts"
dotnet run --project src/Vex/Vex.csproj -f net11.0 --no-restore "-p:ArtifactsPath=$vexWorkRoot/artifacts"
~~~

应用版本在 Directory.Build.props，框架默认值在 build/ProjectDefaults.props，依赖版本变量在 build/Versions.props，Directory.Packages.props 维护中央包声明，SDK 由 global.json 选择。主分支使用 .NET 11 RC；Win7 兼容通过 VC-LTL + YY-Thunks 在主线实现（2026-11-21 起）。应用图标以根目录 logo.svg、logo.png、logo.ico 为源；共享库经 NuGet 消费，本地联调和五 RID NativeAOT 发布见开发文档。

## 待优化

- [ ] 即时编辑（所见即所得）定位为**体验性功能**：默认编辑模式为源码，需在布局菜单显式切换才会进入即时编辑。当前点击段落后偶发编辑文字与渲染预览叠印、块间切换偶有字号/字体跳动，AOT 发布版比开发构建更易复现。SVG 图片渲染（独立成段与段内行内）已修复；段内行内大图的段落行框在异步加载完成后可能短暂与图片错位，滚动后恢复。问题在持续修复中。
- [ ] 长文档阅读模式在连续滚动后，新暴露的区域可能整段暂不渲染，交互（点击/再次滚动）后恢复；布局与块物化状态经探针验证正常，属呈现层问题。疑似与远程桌面会话或特定显卡驱动下的 GPU 合成路径相关（SkiaSharp 当前为预发布版本）。临时缓解：出现空白时最小化再还原窗口（或轻微滚动）即可强制重绘。

## 许可证

项目使用 [MIT](LICENSE)。依赖与维护者见 [鸣谢](docs/鸣谢.md)，浏览器原型本地依赖见 [许可说明](design/Third-Party-Licenses.html)。
