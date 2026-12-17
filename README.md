# Vex.Next

维刻 Vex 的 AwAUI 引擎重写线。工程与命名空间仍为 `Vex.*`，本仓成熟后整体转正。

- 需求：[docs/需求文档.md](docs/需求文档.md)
- 概要设计：[docs/概要设计.md](docs/概要设计.md)
- 详细设计：[docs/详细设计.md](docs/详细设计.md)
- 界面真值：[design/](design/README.md)（原型，唯一样式事实源）

## 命令行

把发布包的 `cli` 目录加入 PATH，运行 `vex --help`。从源码运行可用 `dotnet run --project src/Vex.Console -- --help`。桌面程序仍支持 `--git-run` 和 `--mcp-bridge`。

```text
vex git status
vex git -C "my workspace" log 10
vex git diff README.md
vex git commit -m "docs: update guide" -- README.md "docs/user guide.md"
vex git push main
vex convert "notes 1.md" "notes 1.html"
vex convert report.md report.docx
vex convert report.md report.png
vex convert report.md report.pdf
vex convert page.html page.md
```

Git 默认从当前目录查找仓库，文件路径相对仓库根目录。提交会包含已经暂存的改动，显式传 `--all` 可提交全部变更。转换按扩展名选择格式，覆盖已有输出须加 `--force`。退出码 0 表示成功，1 表示执行失败，2 表示用法或格式不支持。

转换支持将 `.md`、`.markdown`、`.mdown` 和 `.txt` 转为 HTML、Word、PNG 长图或 A4 分页 PDF。PDF 采用图像分页，文字无法直接搜索或选取。PNG 与 PDF 使用文档目录内的本地图片，渲染上限为 6400 万像素。HTML 保留相对图片链接，移动导出文件时请保留图片的相对位置。
