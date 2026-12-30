<div align="center">

<img src="logo.png" width="128" alt="维刻 Vex" />

# 维刻 Vex

基于 AwAUI 引擎的本地 Markdown 写作工作区。

[![License: MIT](https://img.shields.io/badge/License-MIT-blue.svg)](LICENSE)

</div>

## 截图

<div align="center">
<img src="docs/bundle/images/工作区与大纲.png" width="720" alt="工作区与大纲" />
<p><sub>文件列表 + 即时编辑 + 大纲导航</sub></p>
<img src="docs/bundle/images/源码对照.png" width="720" alt="源码对照" />
<p><sub>源码与实时预览分屏</sub></p>
<img src="docs/bundle/images/思维导图.png" width="720" alt="思维导图" />
<p><sub>文章结构思维导图</sub></p>
</div>

## 功能

- **即时编辑**——所见即所得，写完即渲染，无源码/预览切换
- **四视图**——即时编辑、源码对照、阅读、思维导图，八种布局组合
- **十三套排版主题**——正文排版一键切换，标题/引用/段落独立样式
- **九套配色**——浅色/深色 + 九套配色方案 + 自定义配色
- **Mermaid 图表**——33 种图表原生渲染，零浏览器依赖
- **代码高亮**——Arc Monarch 引擎，40+ 语言语法着色
- **数学公式**——LaTeX 行内/块级渲染，化学方程式支持
- **图片管理**——拖放插入、自动复制到 assets、点击放大
- **导出**——HTML、Word（.docx）、PDF 分页、PNG 长图、微信公众号/知乎/掘金
- **Git 面板**——内置提交/推送/分支/历史/差异，文件树状态标识
- **MCP 接口**——AI 客户端通过本机 MCP 协议读写和操作文档
- **导入**——HTML、Word（.docx）、PDF 转 Markdown
- **跨平台**——Windows / Linux / macOS / 鸿蒙

## 安装

从 [Releases](https://github.com/dotnet9/Vex/releases) 下载安装包或绿色版，详细步骤见 [快速开始](docs/bundle/快速开始.md)。

## 命令行

把发布包的 `cli` 目录加入 PATH，运行 `vex --help`；完整命令与参数见 [CLI 文档](docs/CLI.md)，MCP 客户端配置见 [MCP 接口](docs/MCP接口.md)。

```text
vex open notes.md              # 打开文件
vex new notes.md               # 新建文档
vex export notes.md -f pdf -o notes.pdf
vex wechat notes.md -o article.html
vex convert report.md report.docx
vex git status
vex git log -n 10
vex git diff README.md
vex git commit -m "docs: update" -- README.md
vex git push main
```

## 文档

- [快速开始](docs/bundle/快速开始.md)
- [需求文档](docs/需求文档.md)
- [概要设计](docs/概要设计.md)
- [详细设计](docs/详细设计.md)
- [界面原型](design/README.md)

## License

[MIT](LICENSE)
