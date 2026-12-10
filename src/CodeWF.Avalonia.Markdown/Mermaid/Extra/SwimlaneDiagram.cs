using System.Text.RegularExpressions;

using Mermaider.Models;

using MermaidRenderOptions = Mermaider.Models.RenderOptions;

namespace CodeWF.Avalonia.Markdown.Mermaid.Extra;

/// <summary>泳道图（swimlane / swimlane-beta [LR|TB]）：subgraph 即泳道，节点用 flowchart
/// 记号（[]/{}/[()]/(())），边支持标签与虚线；LR 泳道为竖列、TB 为横行，节点在泳道内
/// 按声明序排布，跨道边直接连心（端点裁剪到盒缘）。classDef/class 与 accTitle 容忍忽略。</summary>
internal static class SwimlaneDiagram
{
    internal enum NodeShape { Rect, Diamond, Stadium, Circle }

    internal sealed record LaneNode(string Id, string Label, NodeShape Shape, int Lane, int OrderInLane);

    internal sealed record Lane(string Id, string Title, int Index);

    internal sealed record EdgeInfo(string From, string To, string? Label, bool Dashed);

    internal sealed record Model(bool Horizontal, List<Lane> Lanes, List<LaneNode> Nodes, List<EdgeInfo> Edges);

    private static readonly Regex NodeToken = new(
        @"^(?<id>[\w.\-]+)\s*(?:
            \(\[\s*(?<stadium>[^\]]*?)\s*\]\) |
            \(\(\s*(?<circle>[^\)]*?)\s*\)\) |
            \{\s*(?<diamond>[^\}]*?)\s*\} |
            \[\s*(?<rect>[^\]]*?)\s*\]
        )?$",
        RegexOptions.Compiled | RegexOptions.IgnorePatternWhitespace);

    public static string Render(string source, MermaidRenderOptions options)
    {
        var model = Parse(source);
        var palette = ExtraPalette.From(options);
        var svg = new ExtraSvgBuilder();

        const float laneHeader = 44;
        const float nodeW = 158, nodeH = 46, diamondH = 74;
        const float laneGap = 26, nodeGap = 34, margin = 26, lanePad = 56;

        var laneCount = Math.Max(model.Lanes.Count, 1);
        var perLaneCounts = model.Nodes.GroupBy(n => n.Lane).ToDictionary(g => g.Key, g => g.Count());

        // 泳道主轴尺寸：头部 + 道内节点堆叠高度 + 垫底。
        var laneMains = new float[laneCount];
        for (var i = 0; i < laneCount; i++)
            laneMains[i] = laneHeader + lanePad / 2 + perLaneCounts.GetValueOrDefault(i) * (nodeH + nodeGap) - nodeGap + lanePad / 2;

        var laneCross = nodeW + lanePad;                       // 泳道横宽（LR 为列宽 / TB 为行高外的行宽基准）
        var maxStackHeight = laneMains.DefaultIfEmpty(laneHeader + lanePad).Max();

        // 画布：
        // LR —— x 轴跨泳道（列宽 laneCross），y 轴为最高泳道内容；TB —— y 轴跨泳道，x 轴为最宽行。
        var maxRowWidth = 0f;
        for (var i = 0; i < laneCount; i++)
            maxRowWidth = Math.Max(maxRowWidth, perLaneCounts.GetValueOrDefault(i) * (nodeW + nodeGap) - nodeGap);
        var width = model.Horizontal
            ? margin * 2 + laneCount * laneCross + (laneCount - 1) * laneGap
            : margin * 2 + laneHeader + Math.Max(maxRowWidth, laneCross - laneHeader);
        var height = model.Horizontal
            ? margin * 2 + maxStackHeight
            : margin * 2 + laneCount * laneMains.DefaultIfEmpty(laneHeader + lanePad).Sum() + (laneCount - 1) * laneGap;

        // 泳道起点：LR 沿 x、TB 沿 y。
        var laneOffsets = new float[laneCount];
        var offset = margin;
        for (var i = 0; i < laneCount; i++)
        {
            laneOffsets[i] = offset;
            offset += (model.Horizontal ? laneCross : laneMains[i]) + laneGap;
        }

        // 泳道面板 + 标题。
        for (var i = 0; i < laneCount; i++)
        {
            var lane = i < model.Lanes.Count ? model.Lanes[i] : new Lane($"lane{i}", $"Lane {i + 1}", i);
            if (model.Horizontal)
            {
                var panelH = maxStackHeight;
                svg.Rect(laneOffsets[i], margin, laneCross, panelH, ExtraPalette.GroupFill, ExtraPalette.GroupStroke, 1, rx: 10);
                svg.Rect(laneOffsets[i], margin, laneCross, laneHeader, ExtraPalette.GroupHdr, "none", 0, rx: 10);
                svg.Line(laneOffsets[i], margin + laneHeader, laneOffsets[i] + laneCross, margin + laneHeader, ExtraPalette.GroupStroke, 1);
                svg.Text(laneOffsets[i] + laneCross / 2, margin + 27, ExtraText.Ellipsize(lane.Title, laneCross - 16, 13, 600), ExtraPalette.Text, 13, 600);
            }
            else
            {
                svg.Rect(margin, laneOffsets[i], width - margin * 2, laneMains[i], ExtraPalette.GroupFill, ExtraPalette.GroupStroke, 1, rx: 10);
                svg.Rect(margin, laneOffsets[i], laneHeader, laneMains[i], ExtraPalette.GroupHdr, "none", 0, rx: 10);
                svg.Line(margin + laneHeader, laneOffsets[i], margin + laneHeader, laneOffsets[i] + laneMains[i], ExtraPalette.GroupStroke, 1);
                DrawVerticalTitle(svg, margin + laneHeader / 2 + 4, laneOffsets[i] + laneHeader + (laneMains[i] - laneHeader) / 2, lane.Title);
            }
        }

        // 节点：道内按声明序沿主轴排队。
        var centers = new Dictionary<string, (double X, double Y)>(StringComparer.Ordinal);
        var sizeOf = new Dictionary<string, (float W, float H)>(StringComparer.Ordinal);
        foreach (var node in model.Nodes.OrderBy(n => n.Lane).ThenBy(n => n.OrderInLane))
        {
            var (w, h) = node.Shape switch
            {
                NodeShape.Diamond => (nodeW + 22, diamondH),
                NodeShape.Circle => (72, 72),
                _ => (nodeW, nodeH),
            };
            sizeOf[node.Id] = (w, h);
            double cx, cy;
            var perCount = perLaneCounts.GetValueOrDefault(node.Lane, 1);
            if (model.Horizontal)
            {
                var contentTop = margin + laneHeader + lanePad / 2;
                cx = laneOffsets[node.Lane] + laneCross / 2;
                cy = contentTop + node.OrderInLane * (h + nodeGap) + h / 2;
            }
            else
            {
                var contentLeft = margin + laneHeader + lanePad / 2;
                var rowContent = perCount * w + (perCount - 1) * nodeGap;
                var laneCenter = contentLeft + (width - margin * 2 - laneHeader - rowContent) / 2;
                cx = laneCenter + node.OrderInLane * (w + nodeGap) + w / 2;
                cy = laneOffsets[node.Lane] + laneMains[node.Lane] / 2;
            }
            centers[node.Id] = (cx, cy);
            DrawNode(svg, node, cx, cy, w, h);
        }

        // 边：连心 + 端点裁剪到盒缘。
        foreach (var edge in model.Edges)
        {
            if (!centers.TryGetValue(edge.From, out var from) || !centers.TryGetValue(edge.To, out var to)) continue;
            var (fw, fh) = sizeOf[edge.From];
            var (tw, th) = sizeOf[edge.To];
            var (sx, sy) = BorderPoint(to.X - from.X, to.Y - from.Y, fw, fh);
            var (ex, ey) = BorderPoint(from.X - to.X, from.Y - to.Y, tw, th);
            svg.Edge(from.X + sx, from.Y + sy, to.X + ex, to.Y + ey,
                ExtraPalette.LineStrong, 1.5, edge.Dashed ? "5 4" : null);
            if (edge.Label is not null)
                svg.EdgeLabel((from.X + to.X) / 2, (from.Y + to.Y) / 2 - 8, edge.Label, ExtraPalette.TextSec, ExtraPalette.BgToken);
        }

        return svg.Build(width, height);
    }

    private static void DrawVerticalTitle(ExtraSvgBuilder svg, double x, double y, string title)
    {
        // 竖排标题：逐字下排（中文自然；拉丁词逐字亦成立）。
        var text = ExtraText.Ellipsize(title, 240, 13, 600);
        var start = y - (text.Length - 1) * 9;
        for (var i = 0; i < text.Length; i++)
            svg.Text(x, start + i * 18, text[i].ToString(), ExtraPalette.Text, 13, 600);
    }

    private static void DrawNode(ExtraSvgBuilder svg, LaneNode node, double cx, double cy, float w, float h)
    {
        var lines = ExtraText.Wrap(node.Label, w - 24, 13);
        var textStart = cy - (lines.Count - 1) * 9 + 4.5;
        switch (node.Shape)
        {
            case NodeShape.Circle:
                svg.Ellipse(cx, cy, w / 2, h / 2, ExtraPalette.NodeFill, ExtraPalette.NodeStroke, 1.25);
                break;
            case NodeShape.Diamond:
                svg.Polygon($"{F(cx)},{F(cy - h / 2)} {F(cx + w / 2)},{F(cy)} {F(cx)},{F(cy + h / 2)} {F(cx - w / 2)},{F(cy)}",
                    ExtraPalette.NodeFill, ExtraPalette.NodeStroke, 1.25);
                break;
            case NodeShape.Stadium:
                svg.Rect(cx - w / 2, cy - h / 2, w, h, ExtraPalette.NodeFill, ExtraPalette.NodeStroke, 1.25, rx: h / 2);
                break;
            default:
                svg.Rect(cx - w / 2, cy - h / 2, w, h, ExtraPalette.NodeFill, ExtraPalette.NodeStroke, 1.25, rx: 8);
                break;
        }
        for (var i = 0; i < lines.Count; i++)
            svg.Text(cx, textStart + i * 18, lines[i], ExtraPalette.Text, 13);
    }

    private static (double X, double Y) BorderPoint(double dx, double dy, double w, double h)
    {
        if (dx == 0 && dy == 0) return (0, 0);
        var scaleX = Math.Abs(dx) < 1e-9 ? double.MaxValue : (w / 2) / Math.Abs(dx);
        var scaleY = Math.Abs(dy) < 1e-9 ? double.MaxValue : (h / 2) / Math.Abs(dy);
        return (dx * Math.Min(scaleX, scaleY), dy * Math.Min(scaleX, scaleY));
    }

    private static string F(double value) => value.ToString("0.##", System.Globalization.CultureInfo.InvariantCulture);

    internal static Model Parse(string source)
    {
        var lines = source.Split('\n').Select(l => l.TrimEnd('\r').Trim()).Where(l => l.Length > 0).ToList();
        var header = lines.FirstOrDefault() ?? string.Empty;
        var horizontal = !Regex.IsMatch(header, @"TB\b", RegexOptions.IgnoreCase);

        var lanes = new List<Lane>();
        var nodes = new List<LaneNode>();
        var edges = new List<EdgeInfo>();
        var orderInLane = new Dictionary<int, int>();
        var labels = new Dictionary<string, (string Label, NodeShape Shape)>(StringComparer.Ordinal);
        int? currentLane = null;

        // 已声明节点不再覆盖：边行端点带的是裸 id，先声明的标签/形状/泳道才是权威。
        void AddNode(string id, string label, NodeShape shape)
        {
            if (labels.ContainsKey(id)) return;
            var lane = currentLane ?? 0;
            EnsureLane(lanes, lane);
            labels[id] = (label, shape);
            var order = orderInLane.TryGetValue(lane, out var value) ? value : 0;
            orderInLane[lane] = order + 1;
            nodes.Add(new LaneNode(id, label, shape, lane, order));
        }

        foreach (var line in lines.Skip(1))
        {
            if (line.StartsWith("%%") || line.StartsWith("classDef ") || line.StartsWith("class ")
                || line.StartsWith("style ") || line.StartsWith("accTitle") || line.StartsWith("accDescr")) continue;

            if (line.StartsWith("subgraph "))
            {
                var lane = Regex.Match(line, @"^subgraph\s+(?<id>[\w.\-]+)(?:\s+\[\s*(?<title>[^\]]*)\s*\])?\s*$");
                var id = lane.Success ? lane.Groups["id"].Value : line["subgraph ".Length..].Trim();
                var title = lane.Success && lane.Groups["title"].Success && lane.Groups["title"].Value.Length > 0
                    ? lane.Groups["title"].Value : id;
                currentLane = lanes.Count;
                lanes.Add(new Lane(id, title, lanes.Count));
                continue;
            }
            if (line is "end") { currentLane = null; continue; }

            var parsedEdge = ParseEdgeLine(line, AddNode);
            if (parsedEdge is not null)
            {
                edges.AddRange(parsedEdge.Value.Edges);
                continue;
            }

            var node = NodeToken.Match(line);
            if (node.Success)
            {
                var id = node.Groups["id"].Value;
                var shape = NodeShape.Rect;
                var label = id;
                if (node.Groups["stadium"].Success) { shape = NodeShape.Stadium; label = node.Groups["stadium"].Value; }
                else if (node.Groups["circle"].Success) { shape = NodeShape.Circle; label = node.Groups["circle"].Value; }
                else if (node.Groups["diamond"].Success) { shape = NodeShape.Diamond; label = node.Groups["diamond"].Value; }
                else if (node.Groups["rect"].Success) label = node.Groups["rect"].Value;
                AddNode(id, label, shape);
            }
        }

        if (nodes.Count == 0) throw new FormatException("swimlane diagram needs nodes inside subgraph lanes.");
        return new Model(horizontal, lanes, nodes, edges);
    }

    private static void EnsureLane(List<Lane> lanes, int index)
    {
        while (lanes.Count <= index)
            lanes.Add(new Lane($"lane{lanes.Count}", $"Lane {lanes.Count + 1}", lanes.Count));
    }

    /// <summary>边行：a --> b / a -->|label| b / a -.-> b / 链式 a --> b --> c。
    /// 返回 null 表示这不是边行（交回节点解析）。未知节点以匿名矩形归入当前泳道。</summary>
    private static (List<string> NodeIds, List<EdgeInfo> Edges)? ParseEdgeLine(
        string line, Action<string, string, NodeShape> addNode)
    {
        var arrow = new Regex(@"\s*(?<arrow>\.-->|-\.->|-->)\s*(?:\|\s*(?<label>[^|]*?)\s*\|\s*)?");
        var matches = arrow.Matches(line);
        if (matches.Count == 0) return null;

        var nodeIds = new List<string>();
        var edges = new List<EdgeInfo>();
        var position = 0;
        string? previous = null;
        string lastArrow = "-->";
        string? pendingLabel = null;

        void AddEndpoint(string id)
        {
            addNode(id, id, NodeShape.Rect);
            nodeIds.Add(id);
            if (previous is not null && previous != id)
                edges.Add(new EdgeInfo(previous, id, pendingLabel, lastArrow.Contains("-.-")));
            previous = id;
        }

        foreach (var match in matches.Cast<Match>())
        {
            var segment = line[position..match.Index].Trim();
            position = match.Index + match.Length;
            if (segment.Length > 0) AddEndpoint(segment);
            lastArrow = match.Groups["arrow"].Value;
            pendingLabel = match.Groups["label"].Success ? match.Groups["label"].Value.Trim() : null;
        }
        var tail = line[position..].Trim();
        if (tail.Length > 0) AddEndpoint(tail);
        return (nodeIds, edges);
    }
}
