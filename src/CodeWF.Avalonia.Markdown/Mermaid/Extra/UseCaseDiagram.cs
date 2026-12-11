using System.Text.RegularExpressions;

using Mermaider.Models;

using MermaidRenderOptions = Mermaider.Models.RenderOptions;

namespace CodeWF.Avalonia.Markdown.Mermaid.Extra;

/// <summary>用例图（usecase / usecase-beta [direction LR|TB]）：actor 画小人、
/// systemBoundary 画边界容器（对其成员取包围盒）、用例画椭圆；边支持关联（--）、
/// 虚线 include/extend（..> : include X）、泛化（--|>，空心三角）、聚合/组合端点
/// 圈与叉（--o / --x）；@{} 修饰与 <<stereotype>> 识别 stereotype 文本第二行。</summary>
internal static class UseCaseDiagram
{
    internal enum ElementKind { Actor, UseCase, Literal }

    internal enum EdgeKind { Association, Include, Extend, Generalization, AggregateEnd, AggregateStart, CrossEnd, CrossStart }

    internal sealed record Element(string Id, string Label, ElementKind Kind, string? Stereotype, int? Boundary);

    internal sealed record BoundaryBox(string Id, string Title, List<string> Members);

    internal sealed record EdgeInfo(string From, string To, EdgeKind Kind, string? Label, bool Reversed);

    internal sealed record Model(bool Horizontal, List<Element> Elements, List<BoundaryBox> Boundaries, List<EdgeInfo> Edges);

    public static string Render(string source, MermaidRenderOptions options)
    {
        var model = Parse(source);
        var palette = ExtraPalette.From(options);
        var svg = new ExtraSvgBuilder();

        const float actorW = 64, actorH = 74, caseW = 172, caseH = 54;
        var horizontal = model.Horizontal;

        var sizes = new Dictionary<string, (float W, float H)>(StringComparer.Ordinal);
        foreach (var element in model.Elements)
            sizes[element.Id] = element.Kind == ElementKind.Actor
                ? (actorW, actorH)
                : ((caseW, ExtraText.Wrap(element.Label, caseW - 28, 13).Count * 18 + 34));

        var order = model.Elements.Select(e => e.Id).ToList();
        // 分层只受实线关联/聚合边驱动：include/extend/泛化是修饰关系，参与松弛会把用例顶出边界分组。
        var layout = ExtraLayeredLayout.Arrange(order, sizes.ToDictionary(p => p.Key, p => ((double, double))p.Value),
            model.Edges.Where(e => e.Kind is EdgeKind.Association or EdgeKind.AggregateEnd or EdgeKind.AggregateStart)
                .Select(e => (e.From, e.To)).ToList(), horizontal, nodeGap: 40, layerGap: 84);

        // 元素定位。
        var centers = new Dictionary<string, (double X, double Y)>(StringComparer.Ordinal);
        foreach (var element in model.Elements)
        {
            var (x, y) = layout.Positions[element.Id];
            var (w, h) = sizes[element.Id];
            centers[element.Id] = (x + w / 2, y + h / 2);
        }

        // 边界容器包围盒：先画（垫底），成员被含在内。
        foreach (var boundary in model.Boundaries)
        {
            var members = boundary.Members.Where(id => centers.ContainsKey(id)).ToList();
            if (members.Count == 0) continue;
            var left = members.Min(id => centers[id].X - sizes[id].W / 2) - 18;
            var right = members.Max(id => centers[id].X + sizes[id].W / 2) + 18;
            var top = members.Min(id => centers[id].Y - sizes[id].H / 2) - 34;
            var bottom = members.Max(id => centers[id].Y + sizes[id].H / 2) + 16;
            svg.Rect(left, top, right - left, bottom - top, ExtraPalette.GroupFill, ExtraPalette.GroupStroke, 1, rx: 14);
            svg.Text(left + 14, top + 20, ExtraText.Ellipsize(boundary.Title, (float)(right - left - 28), 13, 600),
                ExtraPalette.TextSec, 13, 600, anchor: "start");
        }

        // 元素：actor 小人 / 用例椭圆。
        foreach (var element in model.Elements)
        {
            var (cx, cy) = centers[element.Id];
            var (w, h) = sizes[element.Id];
            if (element.Kind == ElementKind.Actor)
            {
                DrawActor(svg, cx, cy - 6);
                svg.Text(cx, cy + 26, ExtraText.Ellipsize(element.Label, w + 40, 13, 600), ExtraPalette.Text, 13, 600);
                if (element.Stereotype is not null)
                    svg.Text(cx, cy + 42, element.Stereotype, ExtraPalette.TextMuted, 11);
            }
            else
            {
                svg.Ellipse(cx, cy, w / 2, h / 2, element.Kind == ElementKind.Literal ? ExtraPalette.GroupFill : ExtraPalette.NodeFill,
                    ExtraPalette.NodeStroke, 1.25);
                var lines = ExtraText.Wrap(element.Label, w - 28, 13);
                var start = cy - (lines.Count - 1) * 9 + 4.5;
                for (var i = 0; i < lines.Count; i++)
                    svg.Text(cx, start + i * 18, lines[i], ExtraPalette.Text, 13);
                if (element.Stereotype is not null)
                    svg.Text(cx, cy + h / 2 + 14, element.Stereotype, ExtraPalette.TextMuted, 11);
            }
        }

        // 边。
        foreach (var edge in model.Edges)
        {
            if (!centers.TryGetValue(edge.From, out var from) || !centers.TryGetValue(edge.To, out var to)) continue;
            var (fw, fh) = sizes[edge.From];
            var (tw, th) = sizes[edge.To];
            var (sx, sy) = BorderPoint(to.X - from.X, to.Y - from.Y, fw / 2, fh / 2);
            var (ex, ey) = BorderPoint(from.X - to.X, from.Y - to.Y, tw / 2, th / 2);
            var x1 = from.X + sx;
            var y1 = from.Y + sy;
            var x2 = to.X + ex;
            var y2 = to.Y + ey;

            switch (edge.Kind)
            {
                case EdgeKind.Include:
                case EdgeKind.Extend:
                    svg.Edge(x1, y1, x2, y2, ExtraPalette.LineStrong, 1.4, dash: "5 4");
                    svg.EdgeLabel((x1 + x2) / 2, (y1 + y2) / 2 - 9, edge.Label!, ExtraPalette.AccentText, ExtraPalette.BgToken);
                    break;
                case EdgeKind.Generalization:
                    svg.Line(x1, y1, x2, y2, ExtraPalette.LineStrong, 1.4);
                    DrawTriangle(svg, x2, y2, x1, y1, ExtraPalette.BgToken, ExtraPalette.LineStrong);
                    if (edge.Label is not null)
                        svg.EdgeLabel((x1 + x2) / 2, (y1 + y2) / 2 - 9, edge.Label, ExtraPalette.TextSec, ExtraPalette.BgToken);
                    break;
                case EdgeKind.AggregateEnd:
                case EdgeKind.AggregateStart:
                case EdgeKind.CrossEnd:
                case EdgeKind.CrossStart:
                    svg.Line(x1, y1, x2, y2, ExtraPalette.LineStrong, 1.4);
                    DrawEndMark(svg, x2, y2, edge.Kind is EdgeKind.AggregateEnd or EdgeKind.AggregateStart);
                    break;
                default:
                    svg.Line(x1, y1, x2, y2, ExtraPalette.LineStrong, 1.4);
                    if (edge.Label is not null)
                        svg.EdgeLabel((x1 + x2) / 2, (y1 + y2) / 2 - 9, edge.Label, ExtraPalette.TextSec, ExtraPalette.BgToken);
                    break;
            }
        }

        return svg.Build(layout.Width + 48, layout.Height + 48);
    }

    private static void DrawActor(ExtraSvgBuilder svg, double cx, double cy)
    {
        svg.Ellipse(cx, cy - 18, 8, 8, "none", ExtraPalette.Text, 1.5);
        svg.Line(cx, cy - 10, cx, cy + 6, ExtraPalette.Text, 1.5);
        svg.Line(cx - 11, cy - 4, cx + 11, cy - 4, ExtraPalette.Text, 1.5);
        svg.Line(cx, cy + 6, cx - 9, cy + 18, ExtraPalette.Text, 1.5);
        svg.Line(cx, cy + 6, cx + 9, cy + 18, ExtraPalette.Text, 1.5);
    }

    private static void DrawTriangle(ExtraSvgBuilder svg, double x, double y, double fromX, double fromY, string fill, string stroke)
    {
        var angle = Math.Atan2(y - fromY, x - fromX);
        const double size = 12;
        var w1 = (x - size * Math.Cos(angle - 0.5), y - size * Math.Sin(angle - 0.5));
        var w2 = (x - size * Math.Cos(angle + 0.5), y - size * Math.Sin(angle + 0.5));
        svg.Polygon($"{F(w1.Item1)},{F(w1.Item2)} {F(x)},{F(y)} {F(w2.Item1)},{F(w2.Item2)}", fill, stroke, 1.2);
    }

    private static void DrawEndMark(ExtraSvgBuilder svg, double x, double y, bool circle)
    {
        if (circle) svg.Ellipse(x, y, 4.5, 4.5, ExtraPalette.BgToken, ExtraPalette.LineStrong, 1.2);
        else
        {
            svg.Line(x - 5, y - 5, x + 5, y + 5, ExtraPalette.LineStrong, 1.4);
            svg.Line(x - 5, y + 5, x + 5, y - 5, ExtraPalette.LineStrong, 1.4);
        }
    }

    private static (double X, double Y) BorderPoint(double dx, double dy, double halfW, double halfH)
    {
        if (dx == 0 && dy == 0) return (0, 0);
        var scaleX = Math.Abs(dx) < 1e-9 ? double.MaxValue : halfW / Math.Abs(dx);
        var scaleY = Math.Abs(dy) < 1e-9 ? double.MaxValue : halfH / Math.Abs(dy);
        var scale = Math.Min(scaleX, scaleY);
        return (dx * scale, dy * scale);
    }

    private static string F(double value) => value.ToString("0.##", System.Globalization.CultureInfo.InvariantCulture);

    internal static Model Parse(string source)
    {
        var horizontal = true;
        var elements = new List<Element>();
        var byId = new Dictionary<string, int>(StringComparer.Ordinal);
        var boundaries = new List<BoundaryBox>();
        var edges = new List<EdgeInfo>();
        var currentBoundary = -1;
        var literalSequence = 0;

        int AddElement(string id, string label, ElementKind kind, string? stereotype)
        {
            if (byId.TryGetValue(id, out var index))
            {
                var existing = elements[index];
                if ((label != existing.Label && label != id) || stereotype is not null)
                    elements[index] = existing with { Label = label == id ? existing.Label : label, Stereotype = stereotype ?? existing.Stereotype };
                return index;
            }
            elements.Add(new Element(id, label, kind, stereotype, currentBoundary));
            byId[id] = elements.Count - 1;
            if (currentBoundary >= 0) boundaries[currentBoundary] = boundaries[currentBoundary] with { Members = [.. boundaries[currentBoundary].Members, id] };
            return elements.Count - 1;
        }

        // 边解析：A --> B / A ..> : include X / A -- "label" --> B / A --|> B / A --o B / A <-- B …
        var edgePattern = new Regex(
            @"^\s*(?<from>[\w.\-]+|""[^""]+"")\s*(?<rev1><)?\s*(?<left>--o|o--|--x|x--|\.\.>|\.\.>>|--\|>|--)\s*(?<lquote>""(?<label>[^""]*)"")?\s*(?<arrow>>)?\s*(?<colon>:)?\s*(?<inc>include|extend)?\s*(?<to>[\w.\-]+|""[^""]+"")?\s*$",
            RegexOptions.Compiled);

        foreach (var raw in source.Split('\n').Skip(1))
        {
            var line = raw.TrimEnd('\r').Trim();
            if (line.Length == 0 || line.StartsWith("%%")) continue;

            if (Regex.IsMatch(line, @"^direction\s+TB\b", RegexOptions.IgnoreCase)) { horizontal = false; continue; }
            if (Regex.IsMatch(line, @"^direction\s+LR\b", RegexOptions.IgnoreCase)) { horizontal = true; continue; }

            if (line.StartsWith("systemBoundary "))
            {
                var head = line["systemBoundary ".Length..].Trim();
                var title = Regex.Match(head, @"^[\w.\-]+\s*\[\s*(?<t>[^\]]*)\s*\]$");
                var id = title.Success ? head[..title.Index].Trim() : head.Split(' ')[0];
                var label = title.Success ? title.Groups["t"].Value : id;
                if (label.StartsWith('"') && label.EndsWith('"') && label.Length >= 2) label = label[1..^1];
                currentBoundary = boundaries.Count;
                boundaries.Add(new BoundaryBox(id, label, []));
                continue;
            }
            if (line is "end") { currentBoundary = -1; continue; }

            var actor = Regex.Match(line, @"^actor\s+(?<id>[\w.\-]+)\s*(?:\(\s*(?<label>[^)]*?)\s*\))?\s*(?:@\{[^}]*\})?\s*(?:<<(?<stereo>[^>]*)>>)?\s*$");
            if (actor.Success)
            {
                AddElement(actor.Groups["id"].Value,
                    actor.Groups["label"].Success && actor.Groups["label"].Value.Length > 0 ? Unquote(actor.Groups["label"].Value) : actor.Groups["id"].Value,
                    ElementKind.Actor,
                    actor.Groups["stereo"].Success ? $"<<{actor.Groups["stereo"].Value}>>" : null);
                continue;
            }

            var edge = edgePattern.Match(line);
            if (edge.Success && edge.Groups["to"].Success)
            {
                var fromName = Unquote(edge.Groups["from"].Value);
                var toName = Unquote(edge.Groups["to"].Value);
                var marker = edge.Groups["left"].Value;
                var reversed = edge.Groups["rev1"].Success;
                if (marker == "..>" && edge.Groups["inc"].Success)
                {
                    var kind = edge.Groups["inc"].Value.Equals("include", StringComparison.OrdinalIgnoreCase) ? EdgeKind.Include : EdgeKind.Extend;
                    AddIfMissing(fromName, toName);
                    edges.Add(new EdgeInfo(fromName, toName, kind,
                        kind == EdgeKind.Include ? "«include»" : "«extend»", reversed));
                    continue;
                }
                var edgeKind = marker switch
                {
                    "--|>" => EdgeKind.Generalization,
                    "--o" => EdgeKind.AggregateEnd,
                    "o--" => EdgeKind.AggregateStart,
                    "--x" => EdgeKind.CrossEnd,
                    "x--" => EdgeKind.CrossStart,
                    _ => EdgeKind.Association,
                };
                var label = edge.Groups["label"].Success ? edge.Groups["label"].Value : null;
                AddIfMissing(fromName, toName);
                edges.Add(new EdgeInfo(fromName, toName, edgeKind, label, reversed));
                continue;
            }

            // 独立用例声明：Id("Label") / Id[Label] / "Literal"。
            var useCase = Regex.Match(line, @"^(?<id>[\w.\-]+)\s*(?:\(\s*""?(?<paren>[^)]*?)""?\s*\)|\[\s*""?(?<bracket>[^\]]*?)""?\s*\])?\s*(?:@\{[^}]*\})?\s*(?:<<[^>]*>>)?\s*$");
            if (useCase.Success && useCase.Groups["id"].Success)
            {
                var id = useCase.Groups["id"].Value;
                var label = useCase.Groups["paren"].Success && useCase.Groups["paren"].Value.Length > 0 ? Unquote(useCase.Groups["paren"].Value)
                    : useCase.Groups["bracket"].Success && useCase.Groups["bracket"].Value.Length > 0 ? Unquote(useCase.Groups["bracket"].Value)
                    : id;
                AddElement(id, label, ElementKind.UseCase, null);
                continue;
            }
            if (line.StartsWith('"') && line.EndsWith('"') && line.Length >= 2)
            {
                literalSequence++;
                AddElement($"literal{literalSequence}", line[1..^1], ElementKind.Literal, null);
            }
        }

        if (elements.Count == 0) throw new FormatException("usecase diagram needs actors or use cases.");

        void AddIfMissing(string from, string to)
        {
            if (!byId.ContainsKey(from)) AddElement(from, from, ElementKind.UseCase, null);
            if (!byId.ContainsKey(to)) AddElement(to, to, ElementKind.UseCase, null);
        }
        return new Model(horizontal, elements, boundaries, edges);
    }

    private static string Unquote(string text) => text.StartsWith('"') && text.EndsWith('"') && text.Length >= 2 ? text[1..^1] : text;
}
