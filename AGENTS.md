# AGENTS.md

本仓对每轮会话生效的工作约定。

## Git 与提交

- 仅 main 分支，不建特性分支。
- 提交信息用英文，遵循 Conventional Commits：`feat:` / `fix:` / `docs:` / `refactor:` / `test:` / `chore:` / `release:` 前缀，标题约 15 个单词以内，细节写正文。
- 提交、推送前逐次请示用户；授权不跨轮、不跨任务。
- 全部 git 操作（commit / push / tag）经 Vex 程序执行（--git-run、面板或 MCP），不直接使用命令行 git 工具。
- 构建与验证中间产物放 `E:\github\temp_files`，不入仓。

## 参考仓

- 实现 AwAUI 用法前先查两仓现成用法，避免自研重复造轮子：
  - `E:\github\3Apps\AwAUI`：框架源码 + samples（WorkspaceApp 自绘窗体/TitleBar/多窗）+ templates。
  - `E:\github\3Apps\awam`：成品任务管理器（ArcDesign 主题、Loc i18n、AppStyles 内嵌 CSS、Headless 预览工具、菜单与上下文菜单）。

## 官方文档

- Arc 生态 agent 文档：https://awaui.com/arc/llms.txt （组件 API 全量见 catalog.json；Markdown 组件文档 components/markdown.md；快速规则 packs/rules.txt）。
- awaui CLI 文档：https://awaui.com/docs/cli （`awaui check .` 诊断 .awaui/CSS 问题；`awaui format --check .` 校验格式；`awaui dev` 热重载；CLI 已全局安装）。
- 第三方依赖（Markdig/SkiaSharp 等）不得引入，导出与渲染一律走 AwAUI/作者生态包（详见导出架构决策）。

## 代码

- 零注释：XML 文档注释、行内注释均不写，仅许可声明例外。
- 测试与验证代码一律放 `tests/` 独立工程，禁止进入 `src/` 产品工程。
- catch 必须记录日志，禁止静默吞异常。
- 视图文件只留接线，业务逻辑一律进 ViewModel / Service。
- Core 层零 UI 框架 using，由架构测试锁定。
- 跨文件改动逐文件进行，禁止批量字符串手术。

## 依赖

- AwAUI 与其生态包一律 NuGet 最新版（含预览版），禁止自编译与工程内源码引用；框架本地克隆仅作离线参考。
- 例外：AwA.Arc 三工程（Markdown/StreamMark/Mermaid）为本地影子副本——工程名/程序集/命名空间与上游一致（基线 commit 见 `src/AwA.Arc.StreamMark/UPSTREAM.md`），不发 nuget；上游采纳排版 API 发新包后删影子工程恢复 PackageReference。
- 包版本集中在 `Directory.Packages.props`，不用浮动版本。

## 产品与文案

- UI 文案零硬编码，全部走 i18n 键。
- `design/` 原型是界面的唯一样式事实源，实现不发明原型没有的样式。
- 开源仓严禁出现私有仓路径、内部组件库名等隐私信息，提交信息与代码注释同等管制。

## 文档

- 需求与设计文档只记技术与功能，不写日期、进度叙述与冗余内容；同一事实只在一处维护。


<!-- awaui-debug -->
For AwAUI desktop UI changes, use the awaui-debug skill (.agents/skills/awaui-debug/SKILL.md). Reuse a live session, snapshot before editing and verify the hot-reloaded UI before finishing.

<!-- awaui-rules -->
## AwAUI Coding & Performance Guardrails
- **Intrinsics & casing**: Only 6 intrinsic tags exist (`div`, `text`, `span`, `img`, `svg`, `input`) using lowercase `class="..."`; C#/`.awaui` components use PascalCase `Class="..."`.
- **State & `PropsEqual` stability**: Prefer `[State]` / `[Computed]` / `[Motion]` in `.awaui` `@code` over eager field initializers. Never pass loop-capturing lambdas (`() => Select(item)`) or fresh `.ToList()` collections as child props in `@foreach`; pass data props + stable method groups. Use `{ get; set; }` for mutable props (`init` changes remount subtrees). Read `.Peek()` / `Reactive.Untrack(...)` outside `Build()`, and wrap multi-state writes in `Reactive.Batch(...)`.
- **Zero-rebuild 60–120fps updates**: Never mutate `State<T>.Value` inside `UIClock.Schedule`, `OnPointerMove`, or `OnScroll`, and never read `ScrollController.ReactiveOffset*` in `Build()`. Drive transforms, opacity, and scroll-linked effects with `[Motion]` + `BindVisual` / `Element.SetVisualOverride(in VisualProps)` (use `SetStyleOverride` only for layout-dimension springs). Call `SetPointerCapture` during pointer drags and dispose timers in `OnUnmount()`.
- **Lists & virtualization**: Always put stable `@key` on `@foreach` items. Virtualize collections over ~100 items with `ItemsRepeater` with an explicit constrained viewport (`height`/`max-height` or `flex: 1; min-height: 0`), fixed `ItemHeight`, and cached `ItemTemplate`/`ItemKey` delegates. Keep list rows free of per-row `style="..."`, `id`, `position: relative`, `opacity < 1`, or `transform` to preserve O(1) StyleSharing and O(log N) culling/hit-testing.
- **Styling, text, images & MVVM**: Prefer static CSS classes (`ClassValue.Cx`) over interpolated `style="..."`; avoid universal selectors like `.list :nth-child(odd)` (write `.list > .row:nth-child(odd)`), heavy `backdrop-filter`, and unnecessary `position: sticky` on scroll views; use `rgba(...)` instead of `opacity < 1` on non-leaf containers. Use `Text.BindFormatted` + `contain: layout size` for fast-changing numbers, set `<Image Width Height />` + stable `key` on `ImageSource.FromBytes`/`FromStream`, and use compiled `ObservableStateAdapter.For(...)` disposed in `OnUnmount()` instead of reflection string-path `Binding` or `ToState`/`ToComputed`.
- **Full AI reference**: `https://awaui.com/llms/rules.txt` (or `/llms.txt` for task-scoped packs; append `?locale=zh-CN` for Chinese).
