# AwA.Arc 影子副本（上游基线）

- 上游仓库：https://github.com/AwAUI/AwA.Arc
- 基线：v0.1.17（commit d0fd4f400cc14f7a8a20abfddd578c40df4ad43c，short d0fd4f4）
- 覆盖工程：AwA.Arc.StreamMark / AwA.Arc.Markdown / AwA.Arc.StreamMark.Mermaid
- 本地偏离（同步上游时先核对）：
  1. TargetFrameworks 收敛为 net11.0（上游为 net10.0;net11.0）。
  2. ProjectReference（AwA.Arc.Core / AwA.Arc.Primitives）替换为对应 NuGet 包 0.1.17。
  3. 在 AwA.Arc.StreamMark / Markdown 内实现了排版 API 扩展（标题装饰/缩进/引用底色），补丁清单见下。
- 补丁清单（可反向提炼为上游 PR）：
  1. MarkdownStyle：HeadingScale(level)/HeadingWeight/HeadingAlignment/HeadingBorderColor/HeadingBorderThickness/HeadingBackground/QuoteBackground/ParagraphIndent。
  2. TextBlockView.BuildNode/OnUpdate 与 QuoteBlockView.BuildNode 按上述属性出样式；对齐走 SetTracked alignment，缩进走 AwAUI.Text.ParagraphStyle.TextIndent。
  3. StreamMark.Mermaid：MermaidDiagramRenderer.BuildSvg 在 MermaidRenderer 前分发 `Vex.ExtraDiagrams.ExtraDiagramRenderer.TryRender`（9 个 Mermaider 不覆盖的图表家族：swimlane/usecase/zenuml/agentflow/ishikawa/wardley/cynefin/eventmodeling/grid），工程引用 Vex.Markdown.Extra。
  4. MarkdownView：`FirstVisibleSourceOffset()`（可视区顶部源偏移，复用 CaptureAnchor 遍历 + SourceRangeOf 换算）与 `ViewportScrolled` 事件（内部 ScrollController.Scrolled 转发，Build 内 RequestAfterLayout 幂等挂钩）——支撑阅读滚动联动大纲高亮。
  5. Markdown 组件壳：`OnDiagramSourceEdit` 回调属性（转发至 MarkdownView 同名通道）——支撑图表演染点击编辑源码（Vex 双窗格在用）。
- 基线升级判定（12-23 勘探）：上游 PR #30 已合并，0.3.4 包已等价采纳排版 API（HeadingRule/ParagraphTextIndent/QuoteBackground 系）。三影子工程均含 Vex 私有功能（StreamMark=补丁③④+FrontMatter/TOC/图集/Ruby/InlineText 五个私有视图；Markdown=补丁⑤；Mermaid=补丁③），不可删工程换包。基线升 0.1.17→0.3.4 为三方合并专项（StreamMark 100+ 文件差异+私有视图），待上游大版本稳定后另行立项；届时补丁①②可弃（0.3.4 自带等价物），补丁⑤可一并提上游。
- 回切官包：删三个工程目录，恢复 Vex.csproj 的 PackageReference（等待上游发版含排版 API 后）；Extra 分发补丁随回切提交上游或转为独立包。
