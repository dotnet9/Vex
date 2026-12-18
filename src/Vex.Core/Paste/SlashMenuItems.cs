namespace Vex.Core.Paste;

public sealed record SlashMenuItem(string Label, string Insert);

public static class SlashMenuItems
{
    public static readonly SlashMenuItem[] Default =
    [
        new("标题 1", "# "),
        new("标题 2", "## "),
        new("标题 3", "### "),
        new("无序列表", "- "),
        new("有序列表", "1. "),
        new("任务列表", "- [ ] "),
        new("引用", "> "),
        new("代码块", "```\n\n```"),
        new("表格", "| 列一 | 列二 |\n| --- | --- |\n| 内容 | 内容 |"),
        new("分隔线", "\n---\n"),
        new("图片", "![](https://)"),
    ];
}
