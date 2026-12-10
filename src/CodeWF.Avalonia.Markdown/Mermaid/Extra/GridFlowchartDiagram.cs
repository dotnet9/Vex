using System.Globalization;
using System.Text.RegularExpressions;

using Mermaider.Models;

using MermaidRenderOptions = Mermaider.Models.RenderOptions;

namespace CodeWF.Avalonia.Markdown.Mermaid.Extra;

/// <summary>网格布局 flowchart（config.layout=grid + 节点 @{row,column}）：
/// grid 不是独立图型而是布局指令；本渲染器接管 flowchart/graph 声明了 layout:grid 的情形，
/// 节点按行列定格（取每列最宽/每行最高为格尺寸，格心对齐），连线按相对方位出边并挂标签。
/// 支持方/圆角/体育场/圆圈/菱形节点形与实线/虚线/加粗三种边；state/class 等声明 grid 时仍走 Mermaider。</summary>
internal static class GridFlowchartDiagram
{
    private enum Shape { Rect, Round, Stadium, Circle, Diamond }

    private sealed record Node(string Id, string Label, Shape Shape, int Row, int Column);

    private sealed record Edge(string From, string To, string? Label, string Style);

    private sealed record Model(double ColumnGap, double RowGap, List<Node> Nodes, List<Edge> Edges);

    private static readonly Regex FrontMatter = new(
        @"\A---\s*\r?\n(?<body>.*?)\r?\n---\s*(\r?\n|$)", RegexOptions.Compiled | RegexOptions.Singleline);

    /// <summary>箭头 + 可选尾部标签（A -->|text| B）。</summary>
    private static readonly Regex Arrow = new(
        @"(?<arrow>-\.->|==>|-->|--)\s*(?:\|\s*(?<label>[^|]*?)\s*\|\s*)?", RegexOptions.Compiled);

    /// <summary>节点 token：id + 可选形状（体育场/圆/圆角/菱/方）+ 可选内联 @{row,column}。</summary>
    private static readonly Regex NodeToken = new(
        @"^(?<id>[\w.\-]+)\s*(?:
            \(\[\s*(?<stadium>[^\]]*?)\s*\]\) |
            \(\(\s*(?<circle>[^\)]*?)\s*\)\) |
            \(\s*(?<round>[^)]*?)\s*\) |
            \{\s*(?<diamond>[^\}]*?)\s*\} |
            \[\s*(?<rect>[^\]]*?)\s*\]
        )?\s*
        (?:@\{\s*row:\s*(?<row>\d+)\s*,\s*column:\s*(?<column>\d+)\s*\})?$",
        RegexOptions.Compiled | RegexOptions.IgnorePatternWhitespace);

    public static string Render(string source, MermaidRenderOptions options)
    {
        var model = Parse(source);
        var palette = ExtraPalette.From(options);
        var svg = new ExtraSvgBuilder();

        const float margin = 40;
        var sizes = new Dictionary<string, (float W, float H)>(StringComparer.Ordinal);
        foreach (var node in model.Nodes)
        {
            var lines = ExtraText.Wrap(node.Label, 150, 13);
            var textWidth = lines.Count == 0 ? 30 : lines.Max(l => ExtraText.Measure(l, 13));
            sizes[node.Id] = node.Shape switch
            {
                Shape.Circle => (Math.Max(72, textWidth + 44), Math.Max(72, lines.Count * 18 + 32)),
                Shape.Diamond => (Math.Max(128, textWidth * 1.6f + 64), Math.Max(88, lines.Count * 18 + 60)),
                _ => (Math.Max(96, textWidth + 36), Math.Max(44, lines.Count * 18 + 26)),
            };
        }

        var maxRow = model.Nodes.Max(n => n.Row);
        var maxColumn = model.Nodes.Max(n => n.Column);
        var columnWidths = new float[maxColumn];
        foreach (var node in model.Nodes) columnWidths[node.Column - 1] = Math.Max(columnWidths[node.Column - 1], sizes[node.Id].W);
        var rowHeights = new float[maxRow];
        foreach (var node in model.Nodes) rowHeights[node.Row - 1] = Math.Max(rowHeights[node.Row - 1], sizes[node.Id].H);

        var columnLeft = new float[maxColumn + 1];
        var rowTop = new float[maxRow + 1];
        for (var c = 0; c < maxColumn; c++) columnLeft[c + 1] = columnLeft[c] + columnWidths[c] + 48 + (float)model.ColumnGap;
        for (var r = 0; r < maxRow; r++) rowTop[r + 1] = rowTop[r] + rowHeights[r] + 52 + (float)model.RowGap;
        var width = margin * 2 + columnLeft[maxColumn] - (float)model.ColumnGap - 48;
        var height = margin * 2 + rowTop[maxRow] - (float)model.RowGap - 52;

        var center = new Dictionary<string, (double X, double Y)>(StringComparer.Ordinal);
        foreach (var node in model.Nodes)
        {
            var cx = columnLeft[node.Column - 1] + columnWidths[node.Column - 1] / 2 + margin;
            var cy = rowTop[node.Row - 1] + rowHeights[node.Row - 1] / 2 + margin;
            center[node.Id] = (cx, cy);
            DrawNode(svg, node, cx, cy, sizes[node.Id]);
        }

        foreach (var edge in model.Edges)
        {
            if (!center.TryGetValue(edge.From, out var from) || !center.TryGetValue(edge.To, out var to)) continue;
            var (fx, fy) = from;
            var (tx, ty) = to;
            var (fw, fh) = sizes[edge.From];
            var (tw, th) = sizes[edge.To];

            var dx = tx - fx;
            var dy = ty - fy;
            var (sx, sy) = BorderPoint(dx, dy, fw, fh);
            var (ex, ey) = BorderPoint(-dx, -dy, tw, th);
            var startX = fx + sx;
            var startY = fy + sy;
            var endX = tx + ex;
            var endY = ty + ey;

            var (stroke, dash, strokeWidth) = edge.Style switch
            {
                "dotted" => (ExtraPalette.LineStrong, "2 4", 1.5),
                "thick" => (ExtraPalette.AccentToken, null, 2.2),
                _ => (ExtraPalette.LineStrong, null, 1.5),
            };
            svg.Edge(startX, startY, endX, endY, stroke, strokeWidth, dash);
            if (edge.Label is not null)
                svg.EdgeLabel((startX + endX) / 2, (startY + endY) / 2 - 8, edge.Label, ExtraPalette.TextSec, ExtraPalette.BgToken);
        }

        return svg.Build(width, height);
    }

    /// <summary>盒边出射点：以方向 (dx,dy) 与半宽半高求与盒周的交点。</summary>
    private static (double X, double Y) BorderPoint(double dx, double dy, double w, double h)
    {
        if (dx == 0 && dy == 0) return (0, 0);
        var scaleX = Math.Abs(dx) < 1e-9 ? double.MaxValue : (w / 2) / Math.Abs(dx);
        var scaleY = Math.Abs(dy) < 1e-9 ? double.MaxValue : (h / 2) / Math.Abs(dy);
        var scale = Math.Min(scaleX, scaleY);
        return (dx * scale, dy * scale);
    }

    private static void DrawNode(ExtraSvgBuilder svg, Node node, double cx, double cy, (float W, float H) size)
    {
        var (w, h) = size;
        var x = cx - w / 2;
        var y = cy - h / 2;
        var lines = ExtraText.Wrap(node.Label, 150, 13);
        var textStart = cy - (lines.Count - 1) * 9 + 4.5;
        switch (node.Shape)
        {
            case Shape.Circle:
                svg.Ellipse(cx, cy, w / 2, h / 2, ExtraPalette.NodeFill, ExtraPalette.NodeStroke, 1.25);
                break;
            case Shape.Diamond:
                svg.Polygon($"{F(cx)},{F(y)} {F(x + w)},{F(cy)} {F(cx)},{F(y + h)} {F(x)},{F(cy)}",
                    ExtraPalette.NodeFill, ExtraPalette.NodeStroke, 1.25);
                break;
            case Shape.Stadium:
                svg.Rect(x, y, w, h, ExtraPalette.NodeFill, ExtraPalette.NodeStroke, 1.25, rx: h / 2);
                break;
            case Shape.Round:
                svg.Rect(x, y, w, h, ExtraPalette.NodeFill, ExtraPalette.NodeStroke, 1.25, rx: 18);
                break;
            default:
                svg.Rect(x, y, w, h, ExtraPalette.NodeFill, ExtraPalette.NodeStroke, 1.25, rx: 8);
                break;
        }
        for (var i = 0; i < lines.Count; i++)
            svg.Text(cx, textStart + i * 18, lines[i], ExtraPalette.Text, 13);
    }

    private static string F(double value) => value.ToString("0.##", CultureInfo.InvariantCulture);

    private static Model Parse(string source)
    {
        double columnGap = 0, rowGap = 0;
        var placements = new Dictionary<string, (int Row, int Column)>(StringComparer.Ordinal);

        var body = source;
        var frontMatter = FrontMatter.Match(source);
        if (frontMatter.Success)
        {
            body = source[frontMatter.Length..];
            var config = frontMatter.Groups["body"].Value;
            columnGap = Num(config, @"columnGap:\s*([\d.]+)");
            rowGap = Num(config, @"rowGap:\s*([\d.]+)");
            // placements 区：从 placements: 到下一个低缩进键之间的行。
            var placementZone = Regex.Match(config, @"placements:\s*\r?\n(?<lines>(?:[ \t]+[^\r\n]*\r?\n?)*)");
            var placementLines = placementZone.Success ? placementZone.Groups["lines"].Value.Split('\n') : Array.Empty<string>();
            foreach (var line in placementLines)
            {
                var placement = Regex.Match(line, @"^\s*""?(?<name>[^"":]+?)""?\s*:\s*\{\s*row:\s*(?<r>\d+)\s*,\s*column:\s*(?<c>\d+)\s*\}");
                if (placement.Success)
                    placements[placement.Groups["name"].Value.Trim()] =
                        (int.Parse(placement.Groups["r"].Value), int.Parse(placement.Groups["c"].Value));
            }
        }

        var inlinePlacements = new Dictionary<string, (int Row, int Column)>(StringComparer.Ordinal);
        var labels = new Dictionary<string, (string Label, Shape Shape)>(StringComparer.Ordinal);
        var order = new List<string>();
        var edges = new List<Edge>();

        foreach (var raw in body.Split('\n').Skip(1))
        {
            var line = raw.TrimEnd('\r').Trim();
            if (line.Length == 0 || line.StartsWith("%%")) continue;
            if (line.StartsWith("classDef ") || line.StartsWith("class ") || line.StartsWith("style ")
                || line.StartsWith("subgraph ") || line.StartsWith("end") || line.StartsWith("direction ")
                || line.StartsWith("flowchart") || line.StartsWith("graph")) continue;

            // 按箭头切段：箭头 i 连接段 i 与段 i+1，标签/线型挂在箭头上。
            var matches = Arrow.Matches(line);
            var parts = new List<string>();
            var arrows = new List<(string? Label, string Style)>();
            var position = 0;
            foreach (var arrow in matches.Cast<Match>())
            {
                parts.Add(line[position..arrow.Index].Trim());
                arrows.Add((arrow.Groups["label"].Success ? arrow.Groups["label"].Value.Trim() : null,
                    arrow.Groups["arrow"].Value switch
                    {
                        "-.->" => "dotted",
                        "==>" => "thick",
                        _ => "solid",
                    }));
                position = arrow.Index + arrow.Length;
            }
            parts.Add(line[position..].Trim());

            string? previous = null;
            for (var i = 0; i < parts.Count; i++)
            {
                var (segment, label, style) = (parts[i], i - 1 >= 0 && i - 1 < arrows.Count ? arrows[i - 1].Label : null, i - 1 >= 0 && i - 1 < arrows.Count ? arrows[i - 1].Style : "solid");
                if (segment.Length == 0) continue;
                var token = NodeToken.Match(segment);
                if (!token.Success) continue;
                var id = token.Groups["id"].Value;
                if (!labels.ContainsKey(id))
                {
                    var shape = Shape.Rect;
                    var labelText = id;
                    if (token.Groups["stadium"].Success) { shape = Shape.Stadium; labelText = token.Groups["stadium"].Value; }
                    else if (token.Groups["circle"].Success) { shape = Shape.Circle; labelText = token.Groups["circle"].Value; }
                    else if (token.Groups["round"].Success) { shape = Shape.Round; labelText = token.Groups["round"].Value; }
                    else if (token.Groups["diamond"].Success) { shape = Shape.Diamond; labelText = token.Groups["diamond"].Value; }
                    else if (token.Groups["rect"].Success) labelText = token.Groups["rect"].Value;
                    labels[id] = (labelText, shape);
                    order.Add(id);
                }
                if (token.Groups["row"].Success)
                    inlinePlacements[id] = (int.Parse(token.Groups["row"].Value), int.Parse(token.Groups["column"].Value));

                if (previous is not null && previous != id) edges.Add(new Edge(previous, id, label, style));
                previous = id;
            }
        }

        // 落格：内联 @{row,column} > config placements > 其余按行优先找第一个空格。
        var effective = new Dictionary<string, (int Row, int Column)>(inlinePlacements, StringComparer.Ordinal);
        foreach (var (name, placement) in placements) effective.TryAdd(name, placement);
        var occupied = effective.Values.ToHashSet();
        var columnHint = effective.Count > 0 ? effective.Values.Max(p => p.Column) : Math.Max(2, (int)Math.Ceiling(Math.Sqrt(order.Count)));
        var nodes = order.Select(id =>
        {
            if (effective.TryGetValue(id, out var placement)) return new Node(id, labels[id].Label, labels[id].Shape, placement.Row, placement.Column);
            var row = 1;
            var column = 1;
            while (occupied.Contains((row, column)))
            {
                column++;
                if (column > columnHint) { row++; column = 1; }
            }
            occupied.Add((row, column));
            return new Node(id, labels[id].Label, labels[id].Shape, row, column);
        }).ToList();

        if (nodes.Count == 0) throw new FormatException("grid layout needs at least one node.");
        return new Model(columnGap, rowGap, nodes, edges);
    }

    private static double Num(string text, string pattern)
        => Regex.Match(text, pattern) is { Success: true } match
            && double.TryParse(match.Groups[1].Value, NumberStyles.Float, CultureInfo.InvariantCulture, out var value)
                ? value : 0;
}
