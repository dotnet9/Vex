# Vex 命令行（CLI）

在控制台执行 `vex <命令> [参数]` 完成快捷操作：执行后不启动界面，结果直接输出到控制台，退出码 `0` 成功、`1` 用法错误、`2` 执行失败。

## 命令一览

| 命令 | 说明 |
| --- | --- |
| `vex help` | 显示命令帮助（`--help`、`-h` 等价） |
| `vex version` | 显示版本号（`--version` 等价） |
| `vex git status [路径]` | 显示分支、领先/落后、远端与变更列表 |
| `vex git log [-n 数量] [路径]` | 显示提交历史，默认 10 条 |
| `vex git diff [路径]` | 显示工作区改动补丁 |
| `vex git commit -m <说明> [路径...]` | 提交指定路径，缺省提交全部变更 |
| `vex git push [--tag <名称>]` | 推送分支或标签（HTTPS 用已保存的凭据，SSH 回退系统 git） |
| `vex git pull` | 拉取并快进合并 |
| `vex git tag <名称> [--push]` | 创建标签，可同时推送 |
| `vex git branch [名称]` | 列出分支；带名称时创建分支 |
| `vex export <file.md> [-f html\|pdf\|docx\|png] [-o 输出]` | 导出 Markdown，格式缺省看输出扩展名，再缺省 html |
| `vex wechat <file.md> [-o 输出.html]` | 生成公众号排版 HTML 文件 |
| `vex new <file.md>` | 新建含一级标题的空白文档 |
| `vex open <file>` | 在 Vex 窗口中打开文件（已有运行实例时直接转发） |

## 示例

```bash
# 查看当前仓库状态
vex git status D:\works\my-notes

# 提交并推送
vex git commit -m "修正笔误" D:\works\my-notes\docs
vex git push

# 导出为 PDF 与公众号 HTML
vex export 文章.md -f pdf -o 文章.pdf
vex wechat 文章.md -o 文章.公众号.html

# 新建文档并在 Vex 中打开
vex new 随笔.md
vex open 随笔.md
```

## 说明

- `git` 命令的“路径”可以是仓库内任意目录，缺省为当前目录；推送/拉取使用应用内已保存的访问凭据。
- `vex <非命令路径>`（例如资源管理器双击文件传入的路径）不进入 CLI，按既有规则启动或转发给 Vex 窗口。
- 运行日志仍写入 `%LocalAppData%\Vex\logs`，与 GUI 共用。
