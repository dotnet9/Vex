# Vex 命令行（CLI）

发布包 `cli` 目录提供独立的 `vex` 可执行文件；把该目录加入 PATH 即可在控制台执行。主程序可执行文件（Windows 为 `Vex.exe`，Linux 与 macOS 为 `Vex`）同样接受 `git` / `convert` / `export` / `wechat` 命令与下述内部参数；`open` 与文件路径参数按图形界面启动规则处理。命令执行后不启动界面（`open`、`new` 除外），结果以带前缀的行输出到控制台。

退出码：`0` 成功，`1` 执行失败（stderr 输出 `VEX-ERROR` / `GIT-ERROR` / `MCP-BRIDGE-ERROR` 前缀），`2` 用法错误（stderr 打印用法）。成功结果输出机器可读前缀：转换与新建输出 `VEX-OUTPUT <路径>`，Git 输出 `GIT-STATUS`、`GIT-CHANGE`、`GIT-DIFF`、`GIT-COMMIT`、`GIT-BRANCH`、`GIT-EXEC` 行并以 `GIT-STATUS PASS`、`GIT-LOG PASS` 等结尾。

## 命令一览

| 命令 | 说明 |
| --- | --- |
| `vex help`（`--help`、`-h` 等价） | 显示用法 |
| `vex version`（`--version` 等价） | 显示程序集版本号 |
| `vex git [-C <仓库>] status` | 分支、领先 / 落后与变更列表 |
| `vex git [-C <仓库>] log [-n <1–500>]` | 提交历史，缺省 30 条 |
| `vex git [-C <仓库>] diff [路径]` | 工作区改动补丁；无路径时输出全部变更 |
| `vex git [-C <仓库>] commit -m <说明> (--all \| -- <路径>...)` | 提交全部或指定路径 |
| `vex git [-C <仓库>] push [分支]` | 推送当前或指定分支 |
| `vex git [-C <仓库>] pull` | 拉取并快进合并 |
| `vex git [-C <仓库>] branch [<名称>]` | 列出本地分支；带名称时创建 |
| `vex git [-C <仓库>] tag <名称>` | 创建标签 |
| `vex git [-C <仓库>] push-tag <名称>` | 推送标签 |
| `vex git [-C <仓库>] push --tag <名称>` | 推送标签的等价写法 |
| `vex convert <输入.md/.markdown/.mdown/.txt> <输出.html/.docx/.png/.pdf/.pptx> [--force]` | 按输出扩展名转换 Markdown |
| `vex convert <输入.html/.htm> <输出.md/.markdown> [--force]` | HTML 反向转 Markdown |
| `vex export <输入.md> [-f html\|pdf\|docx\|png\|pptx\|epub] [-o 输出] [--pptx-mode image\|text] [--theme <排版键>] [--force]` | 导出单文件副本（含 EPUB 电子书），`--theme` 使用应用正文排版键，缺省回退默认排版键 |
| `vex wechat <输入.md> [输出.html \| -o 输出.html] [--target wechat\|zhihu\|juejin] [--theme <排版键>]` | 生成面向自媒体的排版 HTML 文件 |
| `vex new [file.md]` | 无参数新建文档窗口；带 `.md` / `.markdown` / `.mdown` / `.txt` 名创建空文件 |
| `vex open <路径>` | 在 Vex 窗口中打开文件 |

`-C` 缺省为当前目录，向上查找仓库根；`log -n` 数量限 1–500。`convert` 与 `export` 同目录临时文件写入后原子替换，自动创建输出目录；目标已存在且无 `--force` 时输出 `VEX-EXISTS` 并以退出码 1 结束。`export` 格式依次取 `-f` / `--format`、输出扩展名，再缺省 `html`；`wechat` 输出缺省为输入同名 `.wechat.html`，`--theme` 使用应用正文排版键。`new` 对已存在文件按冲突失败处理。`vex new`（无参数）与 `vex open` 在已有运行实例时直接转发并退出，否则拉起同发布包的主程序；`vex` 遇到非命令参数打印用法退出，主程序则按图形界面规则把文件路径转发给运行实例。

## 示例

```bash
# 查看仓库状态与最近 20 条提交
vex git status
vex git -C ~/works/notes log -n 20

# 提交指定路径并推送
vex git commit -m "docs: fix typos" -- docs/a.md
vex git push main

# 转换、导出与自媒体 HTML
vex convert 报告.md 报告.docx
vex export 文章.md -f pdf -o out/文章.pdf
vex wechat 文章.md -o 文章.公众号.html --target wechat

# 新建文档并在 Vex 中打开
vex new 随笔.md
vex open 随笔.md
```

## Git 凭据与语言

- HTTPS 远程推送 / 拉取使用环境变量 `VEX_GIT_PAT` 作为访问令牌（用户名 = 令牌，密码为空）；SSH 远程及 libgit2 推送失败时回退系统 `git` 命令。
- Git 输出文案跟随应用已保存的界面语言设置。

## 主程序内部参数

| 参数 | 说明 |
| --- | --- |
| `--git-run <仓库> <动作> [参数] [路径CSV]` | `vex git` 的内部执行形态；动作为 `status` / `commit` / `diff` / `push` / `pull` / `branch` / `tag` / `push-tag` / `log`，`commit` 的路径以逗号分隔 |
| `--mcp-bridge [端口] [令牌]` | MCP stdio 桥接，见 [MCP 接口](MCP接口.md) |
| `--verify-runtime <目录>` | NativeAOT 发布自检：校验随包文档、模板、图标与三工程 × 四语资源后向指定目录写 `verify-runtime.txt` |
| `--software` | 禁用 GPU 渲染启动界面 |
| `--devtools` | 启动时打开开发工具面板 |

经主程序执行时，运行日志（含 CLI 异常）与图形界面共用本地应用数据 `Vex/logs` 目录的按日滚动文件。
