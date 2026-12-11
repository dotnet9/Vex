using System.Text;

using Mermaider.Models;

using MermaidRenderOptions = Mermaider.Models.RenderOptions;

namespace CodeWF.Avalonia.Markdown.Mermaid.Extra;

/// <summary>鱼骨图（ishikawa / ishikawa-beta）：首行问题，缩进层级依次为
/// 类别（主刺）、原因、子原因。经典鱼骨布局：中轴右侧鱼头，类别沿轴上下交替出斜刺，
/// 原因沿刺水平排布，文字按内容宽度反推画布宽度保证不截断。</summary>
internal static class IshikawaDiagram
{
    private sealed record Category(string Name, List<(string Text, List<string> Subs)> Causes);

    public static string Render(string source, MermaidRenderOptions options)
    {
        var (problem, categories) = Parse(source);
        var palette = ExtraPalette.From(options);
        var svg = new ExtraSvgBuilder();

        const float headWidth = 176, headHeight = 56;
        const float branchDx = 64, causeStep = 30;

        var maxCauses = categories.Count == 0 ? 1 : categories.Max(c => c.Causes.Count);
        var branchLength = Math.Clamp(maxCauses * causeStep + 34, 120, 230);

        // 文本反推画布：左侧留白 = 斜刺横向偏移 + 最长原因行宽 + 边距。
        var leftNeed = 60f;
        foreach (var category in categories)
            foreach (var (text, subs) in category.Causes)
            {
                var need = ExtraText.Measure(text, 13, 500) + subs.Sum(sub => ExtraText.Measure(sub, 12) + 18);
                leftNeed = Math.Max(leftNeed, branchDx + need + 24);
            }

        const float spineMargin = 130;
        var spineUsable = Math.Max(340, categories.Count * 120);
        var width = leftNeed + spineUsable + headWidth + 48;
        var height = branchLength * 2 + 96;
        var spineY = height / 2;
        var headX = width - 24 - headWidth;

        // 鱼头 + 中轴。
        svg.Rect(headX, spineY - headHeight / 2, headWidth, headHeight, ExtraPalette.AccentFill, ExtraPalette.AccentStroke, 1.25, rx: 10);
        DrawHeadLabel(svg, headX + headWidth / 2, spineY, problem, headWidth - 20);
        svg.Edge(24, spineY, headX - 2, spineY, ExtraPalette.LineStrong, 2.25);

        var spineStart = leftNeed + 24;
        var spineEnd = headX - 4;
        for (var i = 0; i < categories.Count; i++)
        {
            var above = i % 2 == 0;
            var anchorX = spineStart + spineUsable * ((i + 0.5) / Math.Max(categories.Count, 1));
            var direction = above ? -1 : 1;
            var tipY = spineY + direction * branchLength;

            // 斜刺：轴上锚点 → 上/下尖端。
            svg.Line(anchorX, spineY, anchorX - branchDx, tipY, ExtraPalette.LineStrong, 1.75);

            // 类别标签：刺端胶囊。
            var labelWidth = ExtraText.Measure(categories[i].Name, 14, 600) + 20;
            var labelX = Math.Max(12, anchorX - branchDx - labelWidth / 2);
            svg.Rect(labelX, tipY - 14, labelWidth, 28, ExtraPalette.GroupHdr, ExtraPalette.GroupStroke, 1, rx: 8);
            svg.Text(labelX + labelWidth / 2, tipY + 5, categories[i].Name, ExtraPalette.Text, 14, 600);

            // 原因沿刺水平排布：右端锚在刺上，文字向左延伸。
            for (var k = 0; k < categories[i].Causes.Count; k++)
            {
                var (text, subs) = categories[i].Causes[k];
                var causeY = spineY + direction * ((k + 1) * causeStep);
                var branchX = anchorX - branchDx * (Math.Abs(causeY - spineY) / (double)branchLength);
                svg.Line(branchX, causeY, branchX + 34, causeY, ExtraPalette.Line, 1.25);
                svg.Text(branchX - 8, causeY + 4, ExtraText.Ellipsize(text, leftNeed - branchDx - 20, 13, 500),
                    ExtraPalette.Text, 13, 500, anchor: "end");

                for (var s = 0; s < subs.Count; s++)
                {
                    var subY = causeY + direction * (16 + s * 17);
                    var subX = branchX - 8 - 18;
                    svg.Line(subX + 12, subY, subX + 24, subY, ExtraPalette.LineSoft, 1);
                    svg.Text(subX - 4, subY + 4, ExtraText.Ellipsize(subs[s], leftNeed - branchDx - 60, 12),
                        ExtraPalette.TextSec, 12, anchor: "end");
                }
            }
        }

        if (categories.Count == 0)
        {
            // 无类别：只画鱼头，提示补类别。
            svg.Text(24 + 40, spineY + 5, "—", ExtraPalette.TextMuted, 14);
        }

        return svg.Build(width, height);
    }

    private static void DrawHeadLabel(ExtraSvgBuilder svg, double cx, double cy, string problem, float maxWidth)
    {
        var lines = ExtraText.Wrap(problem, maxWidth, 14, 600);
        var start = cy - (lines.Count - 1) * 9;
        for (var i = 0; i < lines.Count; i++)
            svg.Text(cx, start + i * 18, lines[i], ExtraPalette.AccentText, 14, 600);
    }

    private static (string Problem, List<Category> Categories) Parse(string source)
    {
        var lines = new List<(int Level, string Text)>();
        foreach (var raw in source.Split('\n').Skip(1))
        {
            var trimmed = raw.TrimEnd('\r');
            if (string.IsNullOrWhiteSpace(trimmed)) continue;
            var indent = trimmed.Length - trimmed.TrimStart().Length;
            lines.Add((indent, trimmed.Trim()));
        }
        if (lines.Count == 0) throw new FormatException("ishikawa diagram needs a problem line.");

        // 层级以问题行缩进为基准：同缩进（0）为类别，+1 为原因，更深为子原因。
        // 问题行与类别行常为同一缩进，直接按绝对缩进分级会把全部类别并进第一根刺。
        var problemIndent = lines[0].Level;
        var unit = Math.Max(1, lines.Where(l => l.Level - problemIndent > 0).Min(l => l.Level - problemIndent));
        int LevelOf(int indent) => (indent - problemIndent) / unit;

        var problem = lines[0].Text;
        var categories = new List<Category>();
        Category? current = null;
        (string Text, List<string> Subs)? currentCause = null;
        foreach (var (indent, text) in lines.Skip(1))
        {
            switch (LevelOf(indent))
            {
                case 0:
                    current = new Category(text, []);
                    categories.Add(current);
                    currentCause = null;
                    break;
                case 1:
                    if (current is null) { current = new Category(text, []); categories.Add(current); break; }
                    currentCause = (text, []);
                    current.Causes.Add(currentCause.Value);
                    break;
                default:
                    if (current is null) { current = new Category(text, []); categories.Add(current); break; }
                    if (currentCause is null)
                    {
                        currentCause = (text, []);
                        current.Causes.Add(currentCause.Value);
                        break;
                    }
                    currentCause.Value.Subs.Add(text);
                    break;
            }
        }
        return (problem, categories);
    }
}
