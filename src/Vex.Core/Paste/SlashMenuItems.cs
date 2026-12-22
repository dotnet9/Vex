using Vex.Core.Mermaid;

namespace Vex.Core.Paste;

public sealed record SlashMenuItem(string Key, string Insert, int Caret = -1, string? InsertKey = null);

public static class SlashMenuItems
{
    public const string MathTemplate = "$$\nx^2 + y^2 = z^2\n$$";

    public static readonly SlashMenuItem[] Default =
    [
        new("Vex.VexL.SlashHeading1", "# "),
        new("Vex.VexL.SlashHeading2", "## "),
        new("Vex.VexL.SlashHeading3", "### "),
        new("Vex.VexL.SlashBulletList", "- "),
        new("Vex.VexL.SlashOrderedList", "1. "),
        new("Vex.VexL.SlashTaskList", "- [ ] "),
        new("Vex.VexL.SlashQuote", "> "),
        new("Vex.VexL.SlashCallout", "> !tip] 提示内容", -1, "Vex.VexL.SlashInsertCallout"),
        new("Vex.VexL.SlashCodeBlock", "```\n\n```", 4),
        new("Vex.VexL.SlashMath", MathTemplate, 3),
        new("Vex.VexL.SlashMermaid", MermaidCatalog.Snippet("flowchart").Trim('\n'), "```mermaid\n".Length),
        new("Vex.VexL.SlashTable", "| 列一 | 列二 |\n| --- | --- |\n| 内容 | 内容 |", -1, "Vex.VexL.SlashInsertTable"),
        new("Vex.VexL.SlashRule", "\n---\n"),
        new("Vex.VexL.SlashImage", "![](https://)", 4),
    ];
}
