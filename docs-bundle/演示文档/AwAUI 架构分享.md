# AwAUI 架构分享：纯 C# 自绘引擎的取舍与性能模型

本文基于框架源码克隆（`D:\github\third_libs\AwAUI`）与官方 agent 文档写成，所有性能守则与机制描述均可回到一手出处核对。

## 是什么：定位与设计取舍

> AwAUI：纯 C# 实现的跨平台自绘 UI 引擎：声明式组件（`.awaui`）+ 标准 CSS + 自研渲染器 + 内建 F12 调试。—— 框架仓库 README（`README.zh-CN.md`）

目标平台覆盖 Windows、macOS、Linux、Android、iOS、HarmonyOS 与 WebAssembly，运行时要求 .NET 10–11。它与控件封装型框架的取舍集中在四点：

1. **自绘而非封装系统控件**：文本、图形、布局在引擎内部完成，平台后端只负责窗口与输入。
2. **标准 CSS 而非私有样式 DSL**。
3. **编译期校验而非运行期试探**：`.awaui` 标记由 `AwAUI.Markup.Compiler` 编译，标签、属性、事件在构建期报错。
4. **一个包起步**：桌面端只引用 `AwAUI.Desktop.App`（用 `.awaui` 标记再加 `AwAUI.Markup`），组合根只有一行：

```csharp
return AwAppBuilder.Create().Run<MainPage>(args);
```

默认渲染为 Direct3D 11 / Metal / OpenGL ES，GPU 不可用时自动回退软件渲染。

源码分层（`src/` 实况）：`AwAUI.UI`（元素树、响应式、时钟）、`AwAUI.Css`（级联与样式共享）、`AwAUI.Markup`（编译器）、`AwAUI.Platform`（平台抽象）、`Windows/AwAUI.Win32`（Win32 后端）、`Headless`（无头渲染）与 `AwAUI.Controls` 等控件包。

## 标记与组件模型

官方性能守则（`awaui.com/llms/rules.txt`）第一条写明：

> Only 6 intrinsic elements exist: `div`, `text`, `span`, `img`, `svg`, `input`。—— 并警告 NEVER emit HTML tags like `<p>`, `<h1>`–`<h6>`, `<button>`, `<a>`。

内建标签沿用 HTML 的小写与 `class="..."` 写法；C#/.awaui 组件则用 PascalCase 的 `Class="..."`：

```html
<div class="card">
  <text class="title" text="架构分享" />
  <img class="cover" src="cover.svg" width="240" height="120" />
  <input class="query" type="search" placeholder="搜索" />
</div>
```

编译器校验器（`src/Markup/AwAUI.Markup.Compiler/Analysis/`）逐标签登记合法属性与事件，拼错属性在编译期给出“最近似名”提示；除六种核心标签外，当前还覆盖 `textarea`、`canvas`、`svg/path` 等扩展标签。

组件状态用三个特性声明，避免在被丢弃的载体上执行急切初始化：

```csharp
@code {
    [State] private readonly State<int> _count = new(0);
    [Computed] private int Doubled => _count.Value * 2;
}
```

守则同时锁定了几个高频错误：

- 不传捕获循环变量的 lambda（如 `() => Select(item)`）或临时 `.ToList()` 作为子属性，否则生成的 `PropsEqual` 比较永远不等，子树反复重挂载。
- 可变属性用 `{ get; set; }` 声明，`init` 会改变子树重挂载语义。
- 每个列表项必须有稳定的 `@key`。

## 响应式与单时钟

引擎的更新通路围绕 `Reactive` 状态与 `UIClock` 单时钟展开（`src/AwAUI.UI/Reactive/`、`src/AwAUI.UI/Media/UIClock.cs`）。守则第 13 条的原文要求：

> NEVER mutate `State<T>.Value` inside 16ms `UIClock.Schedule` loops, `OnPointerMove`, or `OnScroll` handlers.

时序上把“状态写入”与“帧驱动”分离：

```mermaid
sequenceDiagram
  participant Input as 指针/滚轮事件
  participant Clock as UIClock 16ms 帧
  participant State as Reactive 状态
  participant Visual as 视觉覆盖层
  participant Render as 渲染管线
  Input->>Clock: 记录输入意图（不写状态）
  Clock->>State: 帧边界处统一提交
  State->>Visual: [Motion] 驱动 BindVisual / SetVisualOverride
  Visual->>Render: 仅提交视觉属性，无子树重建
```

多状态写入必须放进 `Reactive.Batch(...)`；`State<T>.Peek()` 与 `Reactive.Untrack(...)` 只能在 `Build()` 之外调用——一帧内的依赖图因此是确定的、可合并的。

## 性能模型：为什么 60–120fps

帧预算的算术很朴素：60fps 意味着

$$
T_{\text{frame}}=\frac{1000\ \mathrm{ms}}{60}\approx 16.7\ \mathrm{ms}
$$

要把交互帧压进这个预算，AwAUI 的答案不是“更快地重建 UI”，而是**零重建更新**：高频路径（位移、透明度、滚动联动）用 `[Motion]` 状态 + `BindVisual` / `Element.SetVisualOverride(in VisualProps)`，只覆盖视觉属性，不重跑 `Build()`、不做字符串拼接、不级联样式重算。布局尺寸弹簧动画才用 `SetStyleOverride`，配合 `UIRoot.RequestAfterLayout` 实现“零闪帧”的 FLIP 布局动画——即 Paul Lewis 的 [FLIP 技术](https://aerotwist.com/blog/flip-your-animations/)在自绘引擎里的移植。

第二条支柱是**样式共享与裁剪**。保持列表行干净（无逐行 `style`、无 `id`、无 `position: relative`、无低于 1 的 `opacity`、无 `transform`），引擎才能维持守则所述的“O(1) StyleSharing 与 O(log N) 单调裁剪/命中测试”（实现见 `src/AwAUI.Css/Cascade/StyleEngine.StyleSharing.cs`）。思路与 MDN 对 CSS [`contain`](https://developer.mozilla.org/en-US/docs/Web/CSS/contain) 的建议同源：把失效范围圈死，代价才可预测。

第三条支柱是**虚拟化**。超过约 100 项的集合用 `ItemsRepeater`（`src/AwAUI.Controls/Controls/ItemsRepeater.cs`），前提是给出受约束的视口（`height` / `max-height` 或 `flex: 1; min-height: 0`）、固定 `ItemHeight` 与缓存的 `ItemTemplate`/`ItemKey` 委托。高频数字用 `Text.BindFormatted` 加 `contain: layout size`，做到“零字符串分配、零祖先重排”。

| 手段 | 适用频率 | 禁止场景 |
| :--- | :--- | :--- |
| `State<T>.Value` 常规更新 | 低频（用户操作） | 帧循环内写入 |
| `SetVisualOverride` / `BindVisual` | 60–120fps 连续动画 | 布局尺寸（用 `SetStyleOverride`） |
| `ItemsRepeater` 虚拟化 | 大列表滚动 | 固定小集合（直接 `@foreach` + `@key`） |

> 帧循环里改状态、指针移动里改状态、`Build()` 里读 `ScrollController.ReactiveOffset*`——守则把这三件事并列为最高频的性能事故源。

## 原生窗体与 Win32 命中链

AwAUI 没有放弃系统窗口能力，而是给出三档装饰模式（`WindowDecorations`，定义于 `src/AwAUI.Platform/PlatformBackend.cs`）：

| 模式 | 行为 | 适用 |
| :--- | :--- | :--- |
| `System`（默认） | 系统标题栏与边框 | 标准工具类窗口 |
| `None` | 客户区覆盖全窗，应用自绘标题栏；拖动/最小化/最大化经 `IWindowChrome` | 自绘窗体（如 `samples/WorkspaceApp`） |
| `ExtendClientArea` | 客户区延伸到标题栏区域，保留系统窗口帧、原生阴影与圆角 | 沉浸式内容 + 系统按钮 |

自绘标题栏的核心问题是“哪一块像素该被系统当作标题栏”。Windows 的答案就是 [`WM_NCHITTEST`](https://learn.microsoft.com/windows/win32/inputdev/wm-nchittest) 消息（`0x0084`）：系统在鼠标命中前询问窗口“这点属于什么”。Win32 后端的 `Win32WindowChromeLogic`（`src/Windows/AwAUI.Win32/Input/`）维护命中链，把 `WindowHitTestKind` 映射为 `HTCLIENT`、`HTCAPTION`、`HTMINBUTTON`、`HTMAXBUTTON`、`HTCLOSE` 与八个方向的 `HT*` 返回码：

```mermaid
flowchart LR
  A["系统鼠标移动"] --> B["WM_NCHITTEST (0x0084)"]
  B --> C{"应用层命中结果"}
  C -->|"Default"| D["data-window-region<br/>声明式窗区声明"]
  D --> E["元素树命中测试"]
  E --> F["映射为 HT_* 返回码"]
  C -->|"显式 kind"| F
  F --> G["系统据此决定拖动/缩放/按钮"]
```

应用侧不用逐点写命中逻辑，而是在元素上声明 `data-window-region`；`Window`（`src/AwAUI.UI/Hosting/Window.cs`）在命中返回 `Default` 时自动回落到这棵声明式窗区树。macOS 与 Linux 后端各自实现等价的 chrome 能力，向上收敛为同一套 `IWindowChrome` 接口。

## Markdown 与高亮生态

自绘引擎的文档渲染链路在作者生态里成套提供。官方 Arc 生态文档的定位句是：

> AwA.Arc is a Native AOT-safe C#/.NET port and extension of the Arc design system for AwAUI.

其中与本文直接相关的三件套：

- **StreamMark**：Markdown 查看后端；同系引擎在 Avalonia 侧的实现（`TKCode.Arc.StreamMark`）面向 AI 对话场景：追加式源缓冲、流式中的未完成语法修复、虚拟化的 `TranscriptView`，自绘无 WebView，NativeAOT 安全。
- **Monarch**：代码编辑器的语法引擎，源自 Microsoft Monaco Editor 的 [Monarch 词法描述方案](https://microsoft.github.io/monaco-editor/monarch-docs.html)；生态文档记录其内置 89 种语法语言，其中包括 Markdown（本机克隆 `TKCode.Arc/src/TKCode.Arc.Monarch/Languages/BuiltIn/` 下可核对 `MarkdownLanguage.g.cs`）。
- **Mermaid / RaTeX**：图表经 Mermaider 以 SVG 矢量绘制、不进浏览器（`TKCode.Arc.StreamMark.Mermaid` 包描述原文 "drawn without a browser"），数学公式走 RaTeX。

| 包/组件 | 作用 | 出处 |
| :--- | :--- | :--- |
| `AwA.Arc.*`（NuGet 前缀 `AwAUI.Arc.*`） | Arc 设计系统的 AwAUI 移植：主题、组件、区块 | awaui.com/arc/llms.txt |
| `TKCode.Arc.Monarch` | 纯 .NET Monarch 词法分析器与内置语言定义 | github.com/AIDotNet/TKCode.Arc |
| `TKCode.Arc.StreamMark` | 面向 AI 对话的流式 Markdown 渲染 | 同上 + 本机 `src/TKCode.Arc.StreamMark` |
| `TKCode.Arc.StreamMark.Mermaid` | 无浏览器 Mermaid 矢量图绘制 | 同上 |

设计系统的视觉取舍可参考 [《Refactoring UI》](https://www.refactoringui.com/)（Adam Wathan & Steve Schoger）：先定语义令牌与层级，再谈组件皮肤——Arc 的令牌体系与主题包（`Themes.Corners` / `Themes.Pixel`）走的正是这条路。

## 工程实践

1. **模板起步**：`dotnet new install AwAUI.Templates --prerelease` 后 `dotnet new awaui-app -n MyApp`，一条命令得到可运行骨架。
2. **诊断与校验**：`awaui check .` 诊断 `.awaui` 与 CSS 问题，`awaui format --check .` 校验格式；框架内建 F12 调试面板。
3. **热重载**：`awaui dev` 热重载预览；`AwAUI.PreviewWorker` 与 `samples/_tools/SamplePreview` 支撑无头预览。
4. **无头渲染测试**：`src/Headless/AwAUI.Headless` 提供不进窗口的渲染路径，界面测试不依赖真实显示器。
5. **示例即文档**：`samples/WorkspaceApp`（自绘窗体/标题栏/多窗）、`samples/ControlCatalog`、`samples/MarkupCookbook` 覆盖常见用法，写界面前先查现成实现。

构建期校验与运行期 DevTools 都指向同一棵元素树，问题在哪个阶段暴露都不至于失联。

## 参考资料

以下条目均为可核验的真实出处：

- AwAUI 官方性能与编码守则（规则原文）：<https://awaui.com/llms/rules.txt>
- AwAUI 任务级规则索引：<https://awaui.com/llms.txt>
- Arc 生态 agent 文档与组件目录：<https://awaui.com/arc/llms.txt> · <https://awaui.com/arc/catalog.json>
- awaui CLI 文档：<https://awaui.com/docs/cli>
- 框架与 Arc 生态源码本机克隆：`D:\github\third_libs\AwAUI` · `D:\github\third_libs\TKCode.Arc`
- Microsoft Learn《WM_NCHITTEST message》：<https://learn.microsoft.com/windows/win32/inputdev/wm-nchittest>
- Monaco Editor（MIT）：<https://github.com/microsoft/monaco-editor> · Monarch 文档：<https://microsoft.github.io/monaco-editor/monarch-docs.html>
- TKCode.Arc 仓库与文档：<https://github.com/AIDotNet/TKCode.Arc> · <https://docs.tkcode.si/>
- web.dev 渲染性能（Paul Lewis）：<https://web.dev/articles/rendering-performance>
- FLIP 动画技术（Paul Lewis）：<https://aerotwist.com/blog/flip-your-animations/>
- MDN CSS `contain`：<https://developer.mozilla.org/en-US/docs/Web/CSS/contain>
- 《Refactoring UI》（Adam Wathan & Steve Schoger）：<https://www.refactoringui.com/>

---

## 延伸阅读

- 同类自绘与跨平台思路的对照见 [《Avalonia 跨平台之道》](Avalonia%20跨平台之道.md)。
- 语言与运行时背景见 [《.NET 历史与版本关系》](.NET%20历史与版本关系.md)。
- 架构流程图的画法参考 [《Mermaid 图表图鉴》](Mermaid%20图表图鉴.md)。
- 界面视觉规则见 [《主题设计笔记》](主题设计笔记.md)。
