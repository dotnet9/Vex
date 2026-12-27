# MCP 使用与接口说明

Vex 内置本机 MCP 服务，让支持该连接方式的 AI 客户端读取、编辑和保存当前 Markdown 文档。本文是工具契约、连接方式与安全机制的唯一登记处，与当前源码逐项对应。

## 启用与连接

1. 在设置 → MCP 的「服务」页生成访问令牌、选择端口与授权范围。
2. 点击「启用」，状态显示运行中及端点地址；仅监听本机回环地址 127.0.0.1，端口限 1024–65535，默认 17891。端口被占用时启动失败并提示更换；修改端口须停用后重新启用生效。
3. 在「客户端」页复制 HTTP 或 stdio 桥接配置，填入 AI 客户端；HTTP 页签内置「测试连接」与「读取当前文档」探针，stdio 页签内置「写入测试」探针。
4. 先用只读工具验证，再放开写操作。

独立文档预览窗口不提供 MCP 服务；新手引导进行中所有工具直接失败。

端点为 `http://127.0.0.1:<端口>/mcp/`，仅接受 HTTP POST JSON-RPC：路径不符返回 404，令牌不符返回 401，请求体超过 1 MiB 返回 413，响应一律 `application/json`。服务默认关闭。

## 客户端配置

「客户端」页按已保存的服务地址与令牌生成以下两种形态，可一键复制；修改服务设置后先保存再复制。

HTTP 客户端（需支持自定义请求头）：

```json
{
  "mcpServers": {
    "vex": {
      "url": "http://127.0.0.1:17891/mcp/",
      "headers": { "Authorization": "Bearer <令牌>" }
    }
  }
}
```

stdio 客户端经主程序内置桥接转 HTTP，无需外部脚本。桥接随客户端进程启动，逐行读取 stdin 的 JSON-RPC 请求转发到服务端点，把响应写回 stdout；令牌优先取第三个参数，其次取环境变量 `VEX_MCP_TOKEN`：

```json
{
  "mcpServers": {
    "vex": {
      "command": "<安装目录>/Vex",
      "args": ["--mcp-bridge", "17891"],
      "env": { "VEX_MCP_TOKEN": "<令牌>" }
    }
  }
}
```

`command` 指向安装目录下的主程序可执行文件；设置页生成的配置优先写入当前进程真实路径，无法取得时回退按平台命名（Windows `Vex.exe`，Linux 与 macOS `Vex`）。桥接参数与退出码见 [CLI](CLI.md)。不要把真实令牌提交进仓库或贴进截图。

## 协议

支持 `initialize`、`ping`、`tools/list`、`tools/call` 四个方法；无 `id` 的通知请求不产生 JSON-RPC 响应（HTTP 响应体为空）。`initialize` 返回协议版本 `2025-06-18`、服务名 `vex`、能力 `tools.listChanged=false`。JSON-RPC 错误码：-32700 解析失败、-32600 请求非法、-32601 方法不存在、-32602 参数非法。工具层失败仍返回 HTTP 200，以 `result.isError=true` 与 `content[0].text` 表达；客户端须同时检查 JSON-RPC error 与工具层 error，用户拒绝、文档变化、路径越界或文件失败都不应视为成功。

## 访问范围与路径检查

授权范围四档：**当前文档**（默认）、**当前文件夹**（当前文档所在目录，无文档时为工作区根）、**指定目录**（绝对路径）、**工作区根按根勾选**（多根工作区逐根授权）。

- 勾选工作区根后进入受限模式：仅 `vex_list_files`、`vex_open_document`、`vex_create_document` 与 `vex_git_*` 可用，且 Git 工具要求当前 Git 仓库根位于授权根内；其余工具一律拒绝。
- 路径必须为绝对路径且是受支持的 Markdown 文件；相对解析越出授权目录（`..`、根化路径）拒绝；路径各段与授权根本身存在符号链接时拒绝，防止经链接逃逸。
- 路径比较与归一化按操作系统规则：Windows 大小写不敏感，Linux 与 macOS 区分大小写。

## 确认与撤销

`vex_replace_current_document`、`vex_apply_text_edit`、`vex_insert_text`、`vex_replace_selection`、`vex_replace_text`、`vex_undo`、`vex_redo`、`vex_create_document`、`vex_open_document`、`vex_save_current_document`、`vex_ui_copy_rendered_html` 十一个动作按「修改前确认」开关弹出确认对话框，选择执行或取消，并可勾选「本次运行内记住此选择」（执行＝始终允许，取消＝始终拒绝）。关闭开关后动作直接执行，但访问范围检查仍然有效，不构成新的任意文件授权。记忆随服务停用失效（停用即重建确认门），停用服务会拒绝未决确认。文档编辑可经 `vex_undo` / `vex_redo` 或界面撤销历史回退。

服务不提供删除文件、系统打印、任意外站访问、任意进程启动等能力；界面命令经静态白名单，不构成对整机的远程操控。

## 工具清单（34 个）

无参数工具传空对象；偏移与长度按 .NET 字符串 UTF-16 码元计数，不能直接使用 UTF-8 字节偏移，文本变化后应重新读取再计算。工具实现与参数 schema 见 [McpContractTools.cs](../src/Vex/Modules/Mcp/Services/McpContractTools.cs)。

### Git（当前文档所在仓库）

| 工具 | 参数 / 用途 |
| --- | --- |
| vex_git_status | 无参数；分支、领先 / 落后与变更列表 |
| vex_git_commit | `summary` 必填、`description` 可选；提交当前工作区变更 |
| vex_git_push | 无参数；推送当前分支 |
| vex_git_tag | `name` 必填、`push` 可选布尔；在当前提交创建标签并可选推送 |
| vex_git_pull | 无参数；拉取并快进合并当前分支 |

### 读取与列表

| 工具 | 参数 / 用途 |
| --- | --- |
| vex_get_current_document | 无参数；当前文档内容、路径、文件名与脏状态 |
| vex_get_document_outline | 无参数；标题大纲（层级、编号、标题、行号） |
| vex_get_selection | 无参数；当前选区偏移（UTF-16）与文本 |
| vex_get_rendered_html | 无参数；当前文档渲染后的 HTML 正文 |
| vex_get_app_status | 无参数；状态文本、布局、主题、配色、排版、语言、文档与字数 |
| vex_get_operation_audit | 无参数；最近至多 50 行审计记录及其文件路径 |
| vex_list_files | 无参数；授权范围内 Markdown 文件递归列表（跳过隐藏、系统与重解析点） |

### 文档编辑与文件

| 工具 | 参数 / 用途 |
| --- | --- |
| vex_replace_current_document | `markdown` 必填、`reason` 可选；整体替换正文，可撤销 |
| vex_apply_text_edit | `startOffset`、`length`、`replacement` 必填、`reason` 可选；区间替换，越界拒绝 |
| vex_insert_text | `text` 必填、`offset` 可选（缺省追加文末） |
| vex_replace_selection | `text` 必填、`reason` 可选；替换编辑器当前选区 |
| vex_replace_text | `find`、`replacement` 必填、`replace_all` 可选；目标不唯一且未全选时拒绝 |
| vex_undo / vex_redo | 无参数；撤销 / 重做文档编辑 |
| vex_open_document | `path` 必填、`encodingName` 可选；当前文档有未保存内容时拒绝 |
| vex_create_document | `path`、`content` 必填、`overwrite`、`reason` 可选；默认拒绝覆盖已有文件 |
| vex_save_current_document | 无参数；未命名文档拒绝，必要时走既有保存流程 |
| vex_refresh_preview | 无参数；以当前正文刷新预览 |

### 界面

| 工具 | 参数 / 用途 |
| --- | --- |
| vex_ui_get_state | 无参数；布局、明暗、配色、排版、语言、专注 / 打字机、Git 面板与字数 |
| vex_ui_set_theme | `themeKey`：`system` / `light` / `dark` |
| vex_ui_set_typography | `typographyKey` 必填；应用正文排版键，未知键拒绝 |
| vex_ui_set_language | `cultureName`：`zh-CN` / `zh-Hant` / `en-US` / `ja-JP` |
| vex_ui_set_layout | 六个可选布尔：`sidebarVisible`、`statusBarVisible`、`previewVisible`、`sourceMode`、`lineNumbersVisible`、`compactLayout`；未知键拒绝 |
| vex_ui_show_sidebar_tab | `tab`：`files` / `outline` |
| vex_ui_open_panel | `panel`：`find` / `replace` / `properties` / `wordCount` / `mcpSettings` / `changelog` / `thanks` / `about` |
| vex_ui_refresh_preview | 无参数；经界面命令通道刷新预览 |
| vex_ui_apply_editor_command | `command` 必填；白名单含 undo、redo、bold、italic、strikethrough、highlight、inline_code、heading1–heading6、unordered_list、ordered_list、task_list、quote、insert_link、insert_table、insert_code_block、insert_math、insert_rule、insert_footnote |
| vex_ui_export_current_document | `format`：`HTML` / `PDF` / `PNG` / `Word`；写到源文件旁的同名副本，不经导出对话框 |
| vex_ui_copy_rendered_html | `target`：`wechat` / `zhihu` / `juejin`；复制富 HTML 剪贴板，`juejin` 额外返回 Markdown 文本 |

## 令牌、配置与审计

- 令牌由设置页生成，48 个十六进制字符，保存于应用配置 XML 字段；写盘时加 `dpapi:` 前缀，Windows 经 DPAPI 按当前用户加密，其他平台仅 Base64 编码未加密。客户端配置、环境变量、剪贴板与备份都可能含令牌，换机与分享前先脱敏。
- 配置写入经命名互斥体（`Local\Vex.AppSettings.Write`，最多等待 2 秒）跨进程互斥，避免图形界面与命令行进程并发写互相覆盖。
- 审计追加写入本地应用数据 `Vex/mcp-audit.jsonl`（Windows 通常 `%LOCALAPPDATA%\Vex\mcp-audit.jsonl`），超过 1 MiB 轮转为 `.1.jsonl`；内存保留最近 100 条，设置 → MCP →「审计」页可查看。审计可能含敏感路径与内容摘要，备份需脱敏。

## 源码与验证

| 文件 | 职责 |
| --- | --- |
| [McpProtocol.cs](../src/Vex.Core/Mcp/McpProtocol.cs) | JSON-RPC 方法分发、工具注册与错误码 |
| [McpHostService.cs](../src/Vex/Modules/Mcp/Services/McpHostService.cs) | HttpListener 生命周期、Bearer 鉴权与请求体限制 |
| [McpContractTools.cs](../src/Vex/Modules/Mcp/Services/McpContractTools.cs) | 34 个工具的 schema、范围检查与实现 |
| [McpConfirmationGate.cs](../src/Vex/Modules/Mcp/Services/McpConfirmationGate.cs) | 确认对话框与本次运行记忆 |
| [McpAuditService.cs](../src/Vex/Modules/Mcp/Services/McpAuditService.cs) | 审计内存与磁盘轮转 |
| [McpClientConfigBuilder.cs](../src/Vex/Modules/Mcp/Services/McpClientConfigBuilder.cs) | 两种客户端配置生成 |
| [McpConnectionProbe.cs](../src/Vex/Modules/Mcp/Services/McpConnectionProbe.cs) | 测试连接、读取与写入探针 |
| [McpBridge.cs](../src/Vex/Cli/McpBridge.cs) | stdio 桥接进程 |
| [AppSettingsStore.cs](../src/Vex.Core/Services/AppSettingsStore.cs) | 配置持久化、令牌加密与跨进程互斥 |
| [SettingsPane.awaui](../src/Vex/Modules/Workspace/Views/Workbench/SettingsPane.awaui) | MCP 设置页（服务 / 客户端 / 审计） |

验证覆盖：协议分发与错误码（`tests/Vex.Core.Tests/McpProtocolTests.cs`）、宿主鉴权与请求限制（`tests/Vex.Tests/Services/McpHostServiceTests.cs`）、确认门与审计、桥接往返与令牌解析（`tests/Vex.Tests/Cli/McpBridgeTests.cs`）、配置生成（`tests/Vex.Tests/Services/McpClientConfigBuilderTests.cs`）与界面确认流（`tests/Vex.Tests/UiVerification/McpConfirmationFlowTests.cs`）。真实客户端按 HTTP 与 stdio 两条路径分别联调，并在 Windows、Linux、macOS 确认令牌加密差异与端口行为。
