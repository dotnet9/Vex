using System.Text.RegularExpressions;

using Mermaider.Models;

using MermaidRenderOptions = Mermaider.Models.RenderOptions;

namespace CodeWF.Avalonia.Markdown.Mermaid.Extra;

/// <summary>Agent 流程图（agentflow / agentflow-beta [LR|TB]）：节点 shape 家族
/// （input/task/tool/decision/action/refdoc），flow/global 容器递归嵌套（成员盒纵排），
/// connector 连接器（protocol/endpoint 注脚）；边实线/虚线（-.-）/叉头（--x）+ 标签；
/// flow 声明 @{ view: "collapsed" } 时只画标题条不展开成员。</summary>
internal static class AgentFlowDiagram
{
    internal enum NodeShape { Input, Task, Tool, Decision, Action, RefDoc, Connector }

    internal sealed record FlowNode(string Id, string Label, NodeShape Shape, string? Caption);

    internal sealed record Container(string Id, string Title, bool IsGlobal, bool Collapsed, List<Container> Children, List<FlowNode> Nodes, List<string> MemberIds);

    internal sealed record EdgeInfo(string From, string To, string? Label, string Style);

    internal sealed record Model(bool Horizontal, List<Container> Containers, List<FlowNode> Roots, List<EdgeInfo> Edges, string? Title);

    public static string Render(string source, MermaidRenderOptions options)
    {
        var model = Parse(source);
        var palette = ExtraPalette.From(options);
        var svg = new ExtraSvgBuilder();

        const float nodeW = 178, nodeH = 46, diamondH = 76;
        const float containerPad = 18, containerHeader = 34;
        const float nodeGap = 26, containerGap = 44;
        var margin = 26f + (model.Title is null ? 0 : 40f);

        // 成员盒尺寸。
        var sizes = new Dictionary<string, (float W, float H)>(StringComparer.Ordinal);
        var allNodes = new List<FlowNode>();
        Collect(model.Containers, model.Roots, allNodes);
        foreach (var node in allNodes)
        {
            var lines = ExtraText.Wrap(node.Label, nodeW - 30, 13);
            sizes[node.Id] = node.Shape == NodeShape.Decision
                ? (nodeW + 16, Math.Max(diamondH, lines.Count * 18 + 60))
                : (nodeW, Math.Max(nodeH, lines.Count * 18 + 30));
        }

        // 容器内容尺寸：成员盒沿主轴纵排；子容器先递归定尺寸再算父（声明序无关）。
        var containerSizes = new Dictionary<string, (float W, float H)>(StringComparer.Ordinal);
        float SizeContainer(Container container)
        {
            if (containerSizes.TryGetValue(container.Id, out var known)) return known.Item2;
            if (container.Collapsed)
            {
                containerSizes[container.Id] = (nodeW, containerHeader);
                return containerHeader;
            }
            var innerW = 0f;
            var innerH = 0f;
            foreach (var memberId in container.MemberIds)
            {
                var child = container.Children.FirstOrDefault(c => c.Id == memberId);
                if (child is not null) SizeContainer(child); // 深度优先补齐子容器尺寸
                var (w, h) = child is not null ? containerSizes[child.Id] : sizes[memberId];
                innerW = Math.Max(innerW, w);
                innerH += h + nodeGap;
            }
            innerH = Math.Max(innerH - nodeGap, containerHeader + 16);
            var size = (innerW + containerPad * 2, innerH + containerHeader + containerPad);
            containerSizes[container.Id] = size;
            return size.Item2;
        }
        foreach (var container in model.Containers) SizeContainer(container);

        // 顶层项：根容器 + 根节点一起进分层布局。
        var topOrder = new List<string>();
        var topSizes = new Dictionary<string, (double W, double H)>(StringComparer.Ordinal);
        foreach (var container in model.Containers)
        {
            topOrder.Add(container.Id);
            topSizes[container.Id] = containerSizes[container.Id];
        }
        foreach (var node in model.Roots)
        {
            topOrder.Add(node.Id);
            topSizes[node.Id] = sizes[node.Id];
        }

        var containerById = model.Containers.ToDictionary(c => c.Id, c => c, StringComparer.Ordinal);
        var nodeById = allNodes.ToDictionary(n => n.Id, n => n, StringComparer.Ordinal);
        bool Known(string id) => nodeById.ContainsKey(id) || containerById.ContainsKey(id);
        var edges = model.Edges.Where(e => Known(e.From) && Known(e.To)).ToList();

        // 顶层布局：跨容器边折算到「宿主顶层容器」上参与分层。
        var layout = ExtraLayeredLayout.Arrange(topOrder, topSizes,
            edges.Select(e => (RootOf(e.From), RootOf(e.To))).Where(p => p.Item1 != p.Item2).Distinct().ToList(),
            model.Horizontal, nodeGap: 40, layerGap: 96);

        string RootOf(string id) => FindOwner(model.Containers, id)?.Id ?? id;

        Container? FindOwner(IEnumerable<Container> containers, string id)
        {
            foreach (var container in containers)
            {
                if (container.MemberIds.Contains(id)) return container;
                var nested = FindOwner(container.Children, id);
                if (nested is not null) return container; // 归属顶层容器
            }
            return null;
        }

        // 容器绝对定位（成员沿主轴纵排）。
        var nodeCenters = new Dictionary<string, (double X, double Y)>(StringComparer.Ordinal);
        var containerTops = new Dictionary<string, (double X, double Y)>(StringComparer.Ordinal);
        void Place(Container container, double x, double y)
        {
            containerTops[container.Id] = (x, y);
            var (w, h) = containerSizes[container.Id];
            if (!container.Collapsed)
            {
                var cursorY = y + containerHeader + containerPad / 2;
                foreach (var memberId in container.MemberIds)
                {
                    if (container.Children.FirstOrDefault(c => c.Id == memberId) is { } child)
                    {
                        var childLeft = x + containerPad + (w - containerPad * 2 - containerSizes[child.Id].Item1) / 2;
                        Place(child, childLeft, cursorY);
                        cursorY += containerSizes[child.Id].Item2 + nodeGap;
                    }
                    else
                    {
                        var (nw, nh) = sizes[memberId];
                        nodeCenters[memberId] = (x + containerPad + (w - containerPad * 2 - nw) / 2 + nw / 2, cursorY + nh / 2);
                        cursorY += nh + nodeGap;
                    }
                }
            }
        }
        foreach (var container in model.Containers)
        {
            var (x, y) = layout.Positions[container.Id];
            Place(container, x, y);
        }
        foreach (var node in model.Roots)
        {
            var (x, y) = layout.Positions[node.Id];
            var (w, h) = sizes[node.Id];
            nodeCenters[node.Id] = (x + w / 2, y + h / 2);
        }

        if (model.Title is not null)
            svg.Text((layout.Width + margin * 2) / 2, 26, ExtraText.Ellipsize(model.Title, (float)layout.Width, 16, 600),
                ExtraPalette.Text, 16, 600);

        // 端点可落到容器（flow 到 flow 的引用边，或容器内节点连到外部节点）。
        var containerCenters = new Dictionary<string, (double X, double Y)>(StringComparer.Ordinal);
        foreach (var container in model.Containers)
        {
            var (x, y) = containerTops[container.Id];
            var (w, h) = containerSizes[container.Id];
            containerCenters[container.Id] = (x + w / 2, y + h / 2);
        }
        (double X, double Y) CenterOf(string id) => nodeCenters.TryGetValue(id, out var p) ? p : containerCenters[id];
        (float W, float H) SizeOf(string id) => sizes.TryGetValue(id, out var s) ? s : containerSizes[id];

        // 容器先画（边的底层），边随后压在容器上（容器内的成员边可见），节点最后盖住边端点。
        void DrawContainers(IEnumerable<Container> containers)
        {
            foreach (var container in containers)
            {
                var (x, y) = containerTops[container.Id];
                var (w, h) = containerSizes[container.Id];
                svg.Rect(x, y, w, h, ExtraPalette.GroupFill, ExtraPalette.GroupStroke, 1.25, rx: 12);
                svg.Rect(x, y, w, containerHeader, ExtraPalette.GroupHdr, "none", 0, rx: 12);
                svg.Line(x, y + containerHeader, x + w, y + containerHeader, ExtraPalette.GroupStroke, 1);
                var title = container.IsGlobal ? $"global · {container.Title}" : container.Title;
                svg.Text(x + 14, y + 22, ExtraText.Ellipsize(title, w - 28, 13, 600), ExtraPalette.Text, 13, 600, anchor: "start");
                if (container.Collapsed)
                {
                    svg.Text(x + w / 2, y + containerHeader + 24, "▸ collapsed", ExtraPalette.TextMuted, 12);
                }
                DrawContainers(container.Children);
            }
        }
        DrawContainers(model.Containers);
        foreach (var edge in edges)
        {
            var (fx, fy) = CenterOf(edge.From);
            var (tx, ty) = CenterOf(edge.To);
            var (fw, fh) = SizeOf(edge.From);
            var (tw, th) = SizeOf(edge.To);
            var (sx, sy) = BorderPoint(tx - fx, ty - fy, fw, fh);
            var (ex, ey) = BorderPoint(fx - tx, fy - ty, tw, th);
            var dashed = edge.Style == "dashed";
            var (stroke, width) = edge.Style switch
            {
                "dashed" => (ExtraPalette.Line, 1.3),
                _ => (ExtraPalette.LineStrong, 1.5),
            };
            svg.Edge(fx + sx, fy + sy, tx + ex, ty + ey, stroke, width, dashed ? "5 4" : null,
                edge.Style == "cross" ? ExtraSvgBuilder.ArrowKind.Cross : ExtraSvgBuilder.ArrowKind.Open);
            if (edge.Label is not null)
                svg.EdgeLabel((fx + tx) / 2, (fy + ty) / 2 - 8, edge.Label, ExtraPalette.TextSec, ExtraPalette.BgToken);
        }
        foreach (var node in allNodes.Where(n => nodeCenters.ContainsKey(n.Id)))
            DrawNode(svg, node, nodeCenters[node.Id], sizes[node.Id]);

        return svg.Build(layout.Width + margin * 2, layout.Height + margin * 2);
    }

    private static void Collect(IEnumerable<Container> containers, List<FlowNode> roots, List<FlowNode> into)
    {
        into.AddRange(roots);
        foreach (var container in containers)
        {
            into.AddRange(container.Nodes);
            Collect(container.Children, [], into);
        }
    }

    private static void DrawNode(ExtraSvgBuilder svg, FlowNode node, (double X, double Y) center, (float W, float H) size)
    {
        var (w, h) = size;
        var (cx, cy) = center;
        var x = cx - w / 2;
        var y = cy - h / 2;
        var tag = node.Shape switch
        {
            NodeShape.Input => "input",
            NodeShape.Task => "task",
            NodeShape.Tool => "tool",
            NodeShape.Action => "action",
            NodeShape.RefDoc => "refdoc",
            NodeShape.Connector => "connector",
            _ => null,
        };
        var lines = ExtraText.Wrap(node.Label, w - 30, 13);
        var textStart = cy - (lines.Count - 1) * 9 + 4.5 - (tag is null || node.Shape == NodeShape.Connector ? 0 : 0);

        switch (node.Shape)
        {
            case NodeShape.Decision:
                svg.Polygon($"{F(cx)},{F(y)} {F(x + w)},{F(cy)} {F(cx)},{F(y + h)} {F(x)},{F(cy)}",
                    ExtraPalette.NodeFill, ExtraPalette.NodeStroke, 1.25);
                break;
            case NodeShape.Input:
                svg.Rect(x, y, w, h, ExtraPalette.AccentFill, ExtraPalette.AccentStroke, 1.25, rx: h / 2);
                break;
            case NodeShape.Action:
                svg.Rect(x, y, w, h, ExtraPalette.NodeFill, ExtraPalette.AccentStroke, 1.5, rx: 20);
                break;
            case NodeShape.RefDoc:
                const float fold = 14;
                svg.Path($"M {F(x)} {F(y)} L {F(x + w - fold)} {F(y)} L {F(x + w)} {F(y + fold)} L {F(x + w)} {F(y + h)} L {F(x)} {F(y + h)} Z",
                    ExtraPalette.NodeFill, ExtraPalette.NodeStroke, 1.25);
                break;
            case NodeShape.Connector:
                svg.Rect(x, y, w, h, ExtraPalette.GroupFill, ExtraPalette.LineStrong, 1.25, rx: 10);
                break;
            default:
                svg.Rect(x, y, w, h, ExtraPalette.NodeFill, ExtraPalette.NodeStroke, 1.25, rx: 8);
                break;
        }

        var textY = tag is null ? textStart : textStart - 4;
        for (var i = 0; i < lines.Count; i++)
            svg.Text(cx, textY + i * 18, lines[i], ExtraPalette.Text, 13);
        if (tag is not null && node.Shape != NodeShape.Decision)
            svg.Text(x + 10, y + h - 7, tag, ExtraPalette.TextMuted, 10, anchor: "start");
        if (node.Caption is not null)
            svg.Text(cx, y + h + 13, ExtraText.Ellipsize(node.Caption, w + 60, 11), ExtraPalette.TextMuted, 11);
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
        var header = new Regex(@"^\s*agentflow(?:-beta)?\s*(?<dir>TB|LR)?\s*$", RegexOptions.IgnoreCase);
        var lines = source.Split('\n').Select(l => l.TrimEnd('\r')).Where(l => l.Trim().Length > 0).ToList();
        var horizontal = true;
        var sawHeader = false;

        var title = (string?)null;
        var rootContainers = new List<Container>();
        var roots = new List<FlowNode>();
        var edges = new List<EdgeInfo>();

        // 栈式解析容器嵌套；成员 = 声明序的节点与子容器。
        var stack = new List<Container>();
        Container? CurrentContainer() => stack.Count > 0 ? stack[^1] : null;

        void AddNode(FlowNode node)
        {
            var container = CurrentContainer();
            if (container is null) roots.Add(node);
            else { container.Nodes.Add(node); container.MemberIds.Add(node.Id); }
        }

        void AddContainer(Container container)
        {
            var parent = CurrentContainer();
            if (parent is null) rootContainers.Add(container);
            else { parent.Children.Add(container); parent.MemberIds.Add(container.Id); }
        }

        var nodePattern = new Regex(
            @"^(?<id>[\w.\-]+)\s*\[\s*""?(?<label>[^""]*?)""?\s*\]\s*(?<attrs>@\{[^}]*\})?\s*$");
        var flowPattern = new Regex(@"^flow\s+(?<id>[\w.\-]+)\s*\[\s*""?(?<label>[^""]*?)""?\s*\]\s*(?<attrs>@\{[^}]*\})?$");

        foreach (var raw in lines)
        {
            var line = raw.Trim();
            var head = header.Match(line);
            if (head.Success && !sawHeader)
            {
                sawHeader = true;
                if (head.Groups["dir"].Success) horizontal = !head.Groups["dir"].Value.Equals("LR", StringComparison.OrdinalIgnoreCase);
                continue;
            }
            if (line.StartsWith("title ")) { title = line["title ".Length..].Trim(); continue; }

            if (line is "global" or "global {")
            {
                var container = new Container($"global{rootContainers.Count + stack.Count}", "Global", IsGlobal: true, Collapsed: false, [], [], []);
                AddContainer(container);
                stack.Add(container);
                continue;
            }
            var flow = flowPattern.Match(line);
            if (flow.Success)
            {
                var collapsed = flow.Groups["attrs"].Success && flow.Groups["attrs"].Value.Contains("collapsed");
                var container = new Container(flow.Groups["id"].Value, flow.Groups["label"].Value, IsGlobal: false, collapsed, [], [], []);
                AddContainer(container);
                stack.Add(container);
                continue;
            }
            if (line is "end" or "}")
            {
                if (stack.Count > 0) stack.RemoveAt(stack.Count - 1);
                continue;
            }

            var node = nodePattern.Match(line);
            if (node.Success)
            {
                var attrs = node.Groups["attrs"].Value;
                var shape = ParseShape(attrs);
                string? caption = null;
                var protocol = Regex.Match(attrs, @"protocol:\s*""(?<p>[^""]*)""");
                var endpoint = Regex.Match(attrs, @"endpoint:\s*""(?<e>[^""]*)""");
                if (protocol.Success || endpoint.Success)
                    caption = string.Join("  ", new[] { protocol.Success ? protocol.Groups["p"].Value : null, endpoint.Success ? endpoint.Groups["e"].Value : null }.Where(s => s is not null));
                AddNode(new FlowNode(node.Groups["id"].Value, node.Groups["label"].Value, shape, caption));
                continue;
            }

            // 边行：a --> b / a -.-> b / a --x b / a -- label --> b / 链式。
            // 行内可内联节点定义（a["A"] --> b["B"]），先注册再连边。
            // dashed(-.->) 与 thick(==>) 不含连续双减号，门槛必须同时认这三种箭头记号。
            if (line.Contains("--") || line.Contains("-.->") || line.Contains("==>"))
            {
                foreach (var inline in Regex.Matches(line, @"(?<id>[\w.\-]+)\[\s*""?(?<label>[^""]*?)""?\s*\]").Cast<Match>())
                {
                    var label = inline.Groups["label"].Value;
                    AddNode(new FlowNode(inline.Groups["id"].Value,
                        label.Length > 0 ? label : inline.Groups["id"].Value, NodeShape.Task, null));
                }
                ParseEdgeLine(line, (from, to, label, style) => edges.Add(new EdgeInfo(from, to, label, style)));
            }
        }

        if (roots.Count == 0 && rootContainers.Count == 0) throw new FormatException("agentflow needs nodes or flows.");
        return new Model(horizontal, rootContainers, roots, edges, title);
    }

    private static void FillCache(List<Container> containers, List<FlowNode> roots, List<FlowNode> into)
    {
        into.AddRange(roots);
        foreach (var container in containers)
        {
            into.AddRange(container.Nodes);
            FillCache(container.Children, [], into);
        }
    }

    private static NodeShape ParseShape(string attrs)
    {
        if (!attrs.Contains("shape:")) return NodeShape.Task;
        if (attrs.Contains("input")) return NodeShape.Input;
        if (attrs.Contains("tool")) return NodeShape.Tool;
        if (attrs.Contains("decision")) return NodeShape.Decision;
        if (attrs.Contains("action")) return NodeShape.Action;
        if (attrs.Contains("refdoc")) return NodeShape.RefDoc;
        return NodeShape.Task;
    }

    private static void ParseEdgeLine(string line, Action<string, string, string?, string> add)
    {
        // `a -- label --> b` 先归一为 `a -->|label| b`，后续统一按箭头+可选标签解析。
        var normalized = Regex.Replace(line, @"--\s*(?<label>[^|>\-\r\n]+?)\s*-->", "-->|${label}|");
        var arrow = new Regex(@"\s*(?<arrow>--x|-\.->|==>|-->|--)\s*(?:\|\s*(?<label>[^|]*?)\s*\|\s*)?");
        var matches = arrow.Matches(normalized);
        if (matches.Count == 0) return;
        var position = 0;
        string? previous = null;
        string lastArrow = "-->";
        string? pendingLabel = null;
        foreach (var match in matches.Cast<Match>())
        {
            var segment = normalized[position..match.Index].Trim();
            position = match.Index + match.Length;
            if (segment.Length > 0)
            {
                var id = ExtractId(segment);
                if (previous is not null && previous != id) add(previous, id, pendingLabel, StyleOf(lastArrow));
                previous = id;
            }
            lastArrow = match.Groups["arrow"].Value;
            pendingLabel = match.Groups["label"].Success ? match.Groups["label"].Value.Trim() : null;
        }
        var tail = ExtractId(normalized[position..].Trim());
        if (previous is not null && tail.Length > 0 && previous != tail) add(previous, tail, pendingLabel, StyleOf(lastArrow));
    }

    private static string ExtractId(string segment)
    {
        var match = Regex.Match(segment, @"^(?<id>[\w.\-]+)");
        return match.Success ? match.Groups["id"].Value : segment;
    }

    private static string StyleOf(string arrow) => arrow switch
    {
        var a when a.Contains("-.-") => "dashed",
        "--x" => "cross",
        "==>" => "thick",
        _ => "solid",
    };
}
