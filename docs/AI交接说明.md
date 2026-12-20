# Vex AwAUI 开发交接

在新电脑上使用本仓 `main` 的完整工作树。功能正确性与用户文档安全优先，安装包制作后置。先读 [仓库约定](../AGENTS.md)，按 [需求文档](需求文档.md) 中的 FR 编号验收。Avalonia 版 V2.4.2.1 仅供核对旧行为，界面样式以本仓 [design](../design/) 为准。

## 给接手 AI 的第一项任务

> 先检查已有实现和测试，优先复测文档保护与多窗口冲突。再核对 MCP 的 34 个工具和多根工作区。先写能复现问题的测试，再做最小修复。每个结论写明操作、预期、实际结果及证据，区分代码覆盖、无头测试与实机验证。无需先打包。提交和推送需要当次授权。

架构背景见[概要设计](概要设计.md)和[详细设计](详细设计.md)。[验收登记](验收登记.md)保存复测步骤、逐场景数据和性能口径，[像素对齐核对清单](像素对齐核对清单.md)说明控件差异。交接文档随源码分发，复测无需原电脑上的临时目录。

## 一　文档与恢复

从 [DocumentStore](../src/Vex/Modules/Workspace/Services/DocumentStore.cs)、[DocumentHistory](../src/Vex/Modules/Workspace/Services/DocumentHistory.cs)、[AutoSaveDraftService](../src/Vex/Modules/Workspace/Services/AutoSaveDraftService.cs) 追到 [WorkbenchViewModel](../src/Vex/Modules/Workspace/ViewModels/WorkbenchViewModel.cs) 与 [WorkbenchView](../src/Vex/Modules/Workspace/Views/Workbench/WorkbenchView.awaui.cs)。重点检查 `GuardAsync`、`RunTransitionAsync`、`OpenPathAsync`、`FlushDraftNow` 和 `CreateWindowSession`。

| 需求 | 现有实现与回归入口 | 接手时的验收条件 |
| --- | --- | --- |
| FR-01、02 文件与切换 | 文件编码、字节基线、原子写入、导入未保存状态。见 [DocumentStoreTests](../tests/Vex.Tests/Services/DocumentStoreTests.cs) | 依次用带 BOM 的 UTF-8、无 BOM、GB18030、CRLF 文件验证。取消重读、保存失败或外部仅改变编码时保留内存编辑和原文件 |
| FR-05、08 多窗与草稿 | 独立文档来源、按会话保存草稿、旧草稿读取、失败重试。见 [DraftRecoveryTests](../tests/Vex.Tests/ViewModels/DraftRecoveryTests.cs) | 两窗同时改同一路径、两个未命名文档分别恢复。保存其中一份后另一份仍可恢复。补测独立进程同时提交、恢复后立即关闭和写入中切换 |
| FR-09、11 启动、引导与演示 | 启动偏好、会话快照、六幕门控、退出定位。见 [GuideBarTests](../tests/Vex.Tests/UiVerification/GuideBarTests.cs) | 用有未保存编辑且可撤销和重做的文档进入引导。中途退出、完成、切换独立窗口及接收转发后核对路径、编码、选区、历史、布局和草稿 |
| FR-13 更新 | [UpdateCheckService](../src/Vex/Modules/Help/Services/UpdateCheckService.cs) 按 RID 选资产，下载与交接校验 SHA256 | 缺失或错误校验值、下载中断、取消保存、安装器未就绪均不能导致编辑丢失。分别实测 Windows 安装交接与 Linux、macOS 打开系统安装文件 |

## 二　功能补全与旧版行为

| 优先方向 | 实现或测试入口 | 下一步 |
| --- | --- | --- |
| FR-14 MCP | [McpContractTools](../src/Vex/Modules/Mcp/Services/McpContractTools.cs)、[WorkbenchToolsTests](../tests/Vex.Tests/Services/WorkbenchToolsTests.cs) | 逐工具记录参数、返回值、实际界面或文件变化、拒绝与失败路径。复核行号关闭、系统主题、侧栏切换、替换计数、剪贴板失败和 UI 线程派发 |
| FR-15、17 多根与搜索 | [WorkspaceRootsService](../src/Vex/Modules/Workspace/Services/WorkspaceRootsService.cs)、[FullTextSearchServiceTests](../tests/Vex.Tests/Services/FullTextSearchServiceTests.cs) | 用嵌套根、同名文件和不同排序验证替换与追加、移除保护、拖动归属和重启恢复。核对按根授权、导出路径、搜索分组、命中总数及摘要定位 |
| FR-03、04 编辑、查找与链接 | [MarkdownPreferencesTests](../tests/Vex.Tests/Services/MarkdownPreferencesTests.cs)、[ReaderSelectionTests](../tests/Vex.Tests/UiVerification/ReaderSelectionTests.cs)、[LinkResolverTests](../tests/Vex.Tests/Services/LinkResolverTests.cs) | 复测中英文自动配对、Tab 缩进、即时跨块拖选、撤销重做、富块与长文命中。验证 Ctrl+点击、阅读右键、文件与目录动作、域名不一致确认和外部编辑器发现 |
| FR-06、07、10 导图、渲染与外观 | [章节测试](../tests/Vex.Tests/ViewModels/WorkbenchChapterTests.cs)、[表格测试](../tests/Vex.Tests/UiVerification/TableContextMenuTests.cs) | 核对同名章节、表格转义和键盘导航，逐项切换七项语法。确认四语、界面密度和正文密度互不干扰 |
| FR-12、16 导出与元数据 | [PlatformCopyService](../src/Vex.Core/Export/PlatformCopyService.cs)、[导出测试](../tests/Vex.Export.Tests/)、[工作台交互测试](../tests/Vex.Tests/UiVerification/WorkbenchParityTests.cs) | 检查 Markdown、HTML、PDF、PNG、Word 实物，核对字体、图片、分页、元数据和失败重试。已有三种 HTML 目标断言，实际粘贴到公众号、知乎、掘金编辑器仍需验证，不对外发布 |

## 三　原型复测

浏览器端使用 [capture-parity.cjs](../design/tests/capture-parity.cjs)，原生端使用 [WorkbenchScenes.cs](../tests/Vex.Tests/UiVerification/WorkbenchScenes.cs)。先确认两端正文、选中项、遮罩、弹层和异步资源一致，再看[区域评分](../tests/Vex.Tests/UiVerification/compare-workbench.cjs)。重点检查 35 命令面板、32 Git 图片、37 导图设置、39 保存详情及 41 块菜单。保留实际导出能力，避免为提高得分删掉命令。

## 四　新电脑复测与工程治理

在 Windows 上按 [global.json](../global.json) 安装 .NET SDK。使用符合本机仓库约定的隔离副本和独立临时目录，以下命令从副本根目录运行。AwAUI 桌面改动遵循 [awaui-debug](../.agents/skills/awaui-debug/SKILL.md)。

```powershell
dotnet build Vex.slnx -c Debug
dotnet run --project tests/Vex.Core.Tests -c Debug --no-build
dotnet run --project tests/Vex.Export.Tests -c Debug --no-build
dotnet run --project tests/Vex.Tests -c Debug --no-build
```

原型复测需 Node.js。在副本的 `design/tests` 执行 `npm ci` 和 `npx playwright install chromium`，返回副本根目录执行 `node design/scripts/verify.cjs`，再按验收登记生成两组截图。每次使用空输出目录，核对测试摘要中的失败数和跳过原因。独立截图复测与全套测试重复的用例只计一次。

| 验证基线 | 已有证据 |
| --- | --- |
| Debug 构建 | 0 错误，233 个警告 |
| 自动化 | Core 155、Export 16、工作台 716 项通过，合计 887 通过、0 失败。唯一跳过项为 `RootFillLayoutTests.ZeroViewportAtMount_ThenResize_Height100VhRecovers` |
| 原型及工具 | 85 个脚本静态检查通过，`awaui check .` 通过，`awaui format --check .` 提示 39 个文件需要格式化 |
| Windows 发布 | NativeAOT 自检、安装器编译和绿色版 CLI 检查通过。发布脚本见 [package_windows.ps1](../scripts/package_windows.ps1) |

工程余项包括逐条审查异常日志调用链、收拢视图业务逻辑、清理格式和编译警告。实机测试应覆盖进程冷启动、中文输入法连续输入、动效逐帧重排、跨屏 DPI 及安装升级。导图格式导入导出、minimap 与鸿蒙支持不纳入当前缺陷清单。
