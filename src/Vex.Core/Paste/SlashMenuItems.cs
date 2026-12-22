using Vex.Core.Mermaid;

namespace Vex.Core.Paste;

public sealed record SlashMenuItem(string Key, string Insert, int Caret = -1, string? InsertKey = null);

public static class SlashMenuItems
{
    public const string MathTemplate = "$$\nx^2 + y^2 = z^2\n$$";

    public static readonly SlashMenuItem[] Default =
    [
        new("Vex.Lang.Slash.SlashHeading1", "# "),
        new("Vex.Lang.Slash.SlashHeading2", "## "),
        new("Vex.Lang.Slash.SlashHeading3", "### "),
        new("Vex.Lang.Slash.SlashBulletList", "- "),
        new("Vex.Lang.Slash.SlashOrderedList", "1. "),
        new("Vex.Lang.Slash.SlashTaskList", "- [ ] "),
        new("Vex.Lang.Slash.SlashQuote", "> "),
        new("Vex.Lang.Slash.SlashCallout", "> !tip] 提示内容", -1, "Vex.Lang.Slash.SlashInsertCallout"),
        new("Vex.Lang.Slash.SlashCodeBlock", "```\n\n```", 4),
        new("Vex.Lang.Slash.SlashMath", MathTemplate, 3),
        new("Vex.Lang.Slash.SlashMermaid", MermaidCatalog.Snippet("flowchart").Trim('\n'), "```mermaid\n".Length),
        new("Vex.Lang.Slash.SlashTable", "| 列一 | 列二 |\n| --- | --- |\n| 内容 | 内容 |", -1, "Vex.Lang.Slash.SlashInsertTable"),
        new("Vex.Lang.Slash.SlashRule", "\n---\n"),
        new("Vex.Lang.Slash.SlashImage", "![](https://)", 4),
    ];
}
