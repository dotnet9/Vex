using System.Text.RegularExpressions;

using Mermaider.Models;

using MermaidRenderOptions = Mermaider.Models.RenderOptions;

namespace CodeWF.Avalonia.Markdown.Mermaid.Extra;

/// <summary>Cynefin 框架图（cynefin / cynefin-beta）：四域定式布局——复杂（左上）、
/// 繁复（右上）、混沌（左下）、清晰（右下），中央叠放「混淆」椭圆；域下条目列表化，
/// 域间可用 A --> B : "标签" 声明迁移边。域色取数据类型调色板（渲染期烘焙字面量）。</summary>
internal static class CynefinDiagram
{
    private enum Domain { Complex, Complicated, Clear, Chaotic, Confusion }

    private sealed record Model(string? Title, Dictionary<Domain, List<string>> Items, List<(Domain From, Domain To, string? Label)> Edges);

    private static readonly Domain[] Order = [Domain.Complex, Domain.Complicated, Domain.Chaotic, Domain.Clear];

    public static string Render(string source, MermaidRenderOptions options)
    {
        var model = Parse(source);
        var palette = ExtraPalette.From(options);
        var svg = new ExtraSvgBuilder();

        const float margin = 28, panelW = 386, panelH = 204, gap = 24;
        var titleBand = model.Title is null ? 18 : 52;
        var width = margin * 2 + panelW * 2 + gap;
        var height = titleBand + panelH * 2 + gap + 26;

        if (model.Title is not null)
            svg.Text(width / 2, 32, ExtraText.Ellipsize(model.Title, width - 60, 16, 600), ExtraPalette.Text, 16, 600);

        var hue = 0;
        foreach (var domain in Order)
        {
            var index = Array.IndexOf(Order, domain);
            var x = margin + (index % 2) * (panelW + gap);
            var y = titleBand + index / 2 * (panelH + gap);
            var color = palette.DataTypes[hue++ % palette.DataTypes.Length];

            // 域面板：类型色 8% 底 + 顶部 4px 色带 + 左上域名与惯用实践词。
            svg.Rect(x, y, panelW, panelH, color, ExtraPalette.NodeStroke, 1, rx: 10, opacity: 0.08);
            svg.Rect(x + 10, y + 10, panelW - 20, 4, color, "none", 0, rx: 2);
            svg.Text(x + 12, y + 34, DomainTitle(domain), color, 15, 600, anchor: "start");
            svg.Text(x + 12, y + 52, Practice(domain), ExtraPalette.TextSec, 12, anchor: "start");

        }

        // 中央「混淆」椭圆：盖在四域交界上。
        var center = (x: width / 2, y: titleBand + panelH + gap / 2);
        svg.Ellipse(center.x, center.y, 92, 44, ExtraPalette.BgToken, ExtraPalette.LineStrong, 1.25);
        var confusionItems = model.Items.GetValueOrDefault(Domain.Confusion) ?? [];
        svg.Text(center.x, center.y - (confusionItems.Count == 0 ? -4 : 4), "Confusion", ExtraPalette.Text, 13, 600);
        for (var i = 0; i < Math.Min(confusionItems.Count, 2); i++)
            svg.Text(center.x, center.y + 14 + i * 15, ExtraText.Ellipsize(confusionItems[i], 150, 11), ExtraPalette.TextSec, 11);
        if (confusionItems.Count > 2)
            svg.Text(center.x, center.y + 14 + 2 * 15, $"… +{confusionItems.Count - 2}", ExtraPalette.TextMuted, 11);

        // 域间迁移边：域中心到域中心的二次贝塞尔，标签胶囊压在曲线中点。
        var centers = new Dictionary<Domain, (double X, double Y)>();
        foreach (var domain in Order)
        {
            var index = Array.IndexOf(Order, domain);
            centers[domain] = (margin + (index % 2) * (panelW + gap) + panelW / 2,
                titleBand + index / 2 * (panelH + gap) + panelH / 2);
        }
        foreach (var (from, to, label) in model.Edges)
        {
            if (!centers.TryGetValue(from, out var start) || !centers.TryGetValue(to, out var end)) continue;
            var midX = (start.X + end.X) / 2;
            var midY = (start.Y + end.Y) / 2 + (start.Y == end.Y ? -46 : 0);
            var labelPoint = QuadraticPoint(start, (midX, midY), end, 0.56);
            svg.Path($"M {F(start.X)} {F(start.Y)} Q {F(midX)} {F(midY)} {F(end.X)} {F(end.Y)}",
                "none", ExtraPalette.AccentToken, 1.5, dash: null);
            DrawArrowHead(svg, labelPoint, end, ExtraPalette.AccentToken);
            if (label is not null)
                svg.EdgeLabel(labelPoint.X, labelPoint.Y - 12, label, ExtraPalette.TextMuted, ExtraPalette.BgToken);
        }

        // 条目最后画：压在迁移边上，保证文字始终可读。
        var hueItems = 0;
        foreach (var domain in Order)
        {
            var index = Array.IndexOf(Order, domain);
            var x = margin + (index % 2) * (panelW + gap);
            var y = titleBand + index / 2 * (panelH + gap);
            var color = palette.DataTypes[hueItems++ % palette.DataTypes.Length];

            var items = model.Items.GetValueOrDefault(domain) ?? [];
            var itemY = y + 76;
            const float lineHeight = 21;
            var maxItems = (int)((panelH - 96) / lineHeight);
            for (var i = 0; i < Math.Min(items.Count, maxItems); i++)
            {
                var wrapped = ExtraText.Wrap(items[i], panelW - 48, 13);
                foreach (var (line, lineIndex) in wrapped.Select((l, li) => (l, li)))
                {
                    if (lineIndex == 0) svg.Text(x + 18, itemY, "•", ExtraPalette.TextMuted, 12, anchor: "start");
                    svg.Text(x + 32, itemY + lineIndex * lineHeight, line, ExtraPalette.Text, 13, anchor: "start");
                }
                itemY += lineHeight * wrapped.Count;
            }
            if (items.Count > maxItems)
                svg.Text(x + 12, y + panelH - 10, $"… +{items.Count - maxItems}", ExtraPalette.TextMuted, 12, anchor: "start");
        }

        return svg.Build(width, height);
    }

    private static void DrawArrowHead(ExtraSvgBuilder svg, (double X, double Y) from, (double X, double Y) to, string stroke)
    {
        var angle = Math.Atan2(to.Y - from.Y, to.X - from.X);
        const double size = 8;
        var w1 = (to.X - size * Math.Cos(angle - 0.44), to.Y - size * Math.Sin(angle - 0.44));
        var w2 = (to.X - size * Math.Cos(angle + 0.44), to.Y - size * Math.Sin(angle + 0.44));
        svg.Polygon($"{F(w1.Item1)},{F(w1.Item2)} {F(to.X)},{F(to.Y)} {F(w2.Item1)},{F(w2.Item2)}", stroke, stroke, 1);
    }

    private static (double X, double Y) QuadraticPoint(
        (double X, double Y) start, (double X, double Y) control, (double X, double Y) end, double t)
    {
        var x = (1 - t) * (1 - t) * start.X + 2 * (1 - t) * t * control.X + t * t * end.X;
        var y = (1 - t) * (1 - t) * start.Y + 2 * (1 - t) * t * control.Y + t * t * end.Y;
        return (x, y);
    }

    private static string F(double value) => value.ToString("0.##", System.Globalization.CultureInfo.InvariantCulture);

    private static string DomainTitle(Domain domain) => domain switch
    {
        Domain.Complex => "Complex",
        Domain.Complicated => "Complicated",
        Domain.Clear => "Clear",
        Domain.Chaotic => "Chaotic",
        _ => "Confusion",
    };

    private static string Practice(Domain domain) => domain switch
    {
        Domain.Complex => "emergent practice",
        Domain.Complicated => "good practice",
        Domain.Clear => "best practice",
        Domain.Chaotic => "novel practice",
        _ => string.Empty,
    };

    private static Model Parse(string source)
    {
        string? title = null;
        var items = new Dictionary<Domain, List<string>>();
        var edges = new List<(Domain, Domain, string?)>();
        Domain? current = null;
        var edgePattern = new Regex(
            @"^\s*(?<from>\w+)\s*-->\s*(?<to>\w+)\s*(?::\s*(?<label>"".*?""|.*))?$",
            RegexOptions.Compiled);

        foreach (var raw in source.Split('\n').Skip(1))
        {
            var line = raw.Trim().TrimEnd('\r');
            if (line.Length == 0) continue;

            var edge = edgePattern.Match(line);
            if (edge.Success && TryDomain(edge.Groups["from"].Value, out var from) && TryDomain(edge.Groups["to"].Value, out var to))
            {
                edges.Add((from, to, Unquote(edge.Groups["label"].Value)));
                current = null;
                continue;
            }

            var stripped = Unquote(line);
            if (title is null && line.StartsWith("title ", StringComparison.OrdinalIgnoreCase))
            {
                title = stripped["title ".Length..];
                continue;
            }
            if (TryDomain(stripped, out var domain))
            {
                current = domain;
                items.TryAdd(domain, []);
                continue;
            }
            if (current is { } active)
            {
                items.TryAdd(active, []);
                items[active].Add(stripped);
            }
        }
        if (items.Count == 0) throw new FormatException("cynefin diagram needs at least one domain.");
        return new Model(title, items, edges);
    }

    private static bool TryDomain(string text, out Domain domain)
    {
        domain = default;
        var trimmed = text.Trim();
        if (Enum.TryParse<Domain>(trimmed, ignoreCase: true, out var parsed))
        {
            domain = parsed;
            return true;
        }
        if (trimmed.Equals("disorder", StringComparison.OrdinalIgnoreCase))
        {
            domain = Domain.Confusion;
            return true;
        }
        return false;
    }

    private static string Unquote(string text) => text.Trim().TrimEnd('\r')
        .StartsWith('"') && text.Trim().EndsWith('"') && text.Trim().Length >= 2
            ? text.Trim()[1..^1] : text.Trim();
}
