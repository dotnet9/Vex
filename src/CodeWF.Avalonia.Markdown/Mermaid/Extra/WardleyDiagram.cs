using System.Globalization;
using System.Text.RegularExpressions;

using Mermaider.Models;

using MermaidRenderOptions = Mermaider.Models.RenderOptions;

namespace CodeWF.Avalonia.Markdown.Mermaid.Extra;

/// <summary>Wardley 地图（wardley / wardley-beta）：坐标系 [visibility, evolution]，
/// 横轴演化四阶段（Genesis/Custom Built/Product/Commodity，可被 evolution 指令改名），
/// 纵轴可见度（上高下低）。anchor/component 落点画圆点，evolve 画演化虚线拖尾，
/// 关联线支持 ->、+>、+<>、+'label'>；note 画注释卡；build/buy 等标注缀在标签下。</summary>
internal static class WardleyDiagram
{
    private sealed record Component(string Name, double Visibility, double Evolution, bool IsAnchor,
        string? Annotation, (int Dx, int Dy)? LabelOffset);

    public static string Render(string source, MermaidRenderOptions options)
    {
        var model = Parse(source);
        var palette = ExtraPalette.From(options);
        var svg = new ExtraSvgBuilder();

        const float marginL = 74, marginT = 58, marginB = 30, marginR = 30;
        var width = Math.Clamp(model.Width, 760, 1400);
        var height = Math.Clamp(model.Height, 460, 900);
        var plotW = width - marginL - marginR;
        var plotH = height - marginT - marginB;
        double X(double evolution) => marginL + evolution * plotW;
        double Y(double visibility) => marginT + (1 - visibility) * plotH;

        // 地图底座：标题 + 外框 + 四阶段纵向虚线带 + 顶部阶段名 + 纵轴 Visible/Invisible。
        if (model.Title is not null)
            svg.Text(width / 2, 22, ExtraText.Ellipsize(model.Title, (float)(width - 80), 15, 600), ExtraPalette.Text, 15, 600);
        svg.Rect(marginL, marginT, plotW, plotH, ExtraPalette.BgToken, ExtraPalette.Line, 1, rx: 0);
        var stages = model.StageLabels;
        for (var i = 1; i < 4; i++)
            svg.Line(X(i * 0.25), marginT, X(i * 0.25), marginT + plotH, ExtraPalette.LineSoft, 1, dash: "5 5");
        for (var i = 0; i < 4; i++)
            svg.Text(X(i * 0.25 + 0.125), marginT - 12, stages[i], ExtraPalette.TextSec, 12, 600);
        svg.Text(20, marginT + 16, "Visible", ExtraPalette.TextMuted, 11, anchor: "start");
        svg.Text(20, marginT + plotH - 4, "Invisible", ExtraPalette.TextMuted, 11, anchor: "start");

        var byName = model.Components.ToDictionary(c => c.Name, c => c, StringComparer.Ordinal);

        // 关联线先画（压在点下层）。
        foreach (var link in model.Links)
        {
            if (!byName.TryGetValue(link.From, out var a) || !byName.TryGetValue(link.To, out var b)) continue;
            var from = (X(a.Evolution), Y(a.Visibility));
            var to = (X(b.Evolution), Y(b.Visibility));
            svg.Edge(from.Item1, from.Item2, to.Item1, to.Item2, ExtraPalette.Line, 1.4,
                arrow: link.Plus ? ArrowFrom(link) : ExtraSvgBuilder.ArrowKind.Open);
            if (link.Label is not null)
            {
                svg.EdgeLabel((from.Item1 + to.Item1) / 2, (from.Item2 + to.Item2) / 2 - 8,
                    link.Label, ExtraPalette.TextSec, ExtraPalette.BgToken);
            }
        }

        // 演化拖尾：原位 → 演化位的虚线 + 空心落点。
        foreach (var evolve in model.Evolutions)
        {
            if (!byName.TryGetValue(evolve.Name, out var c)) continue;
            var from = (X(c.Evolution), Y(c.Visibility));
            var to = (X(evolve.Evolution), Y(c.Visibility));
            if (Math.Abs(to.Item1 - from.Item1) < 4) continue;
            svg.Line(from.Item1, from.Item2, to.Item1, to.Item2, ExtraPalette.Line, 1.2, dash: "4 4");
            svg.Ellipse(to.Item1, to.Item2, 5, 5, ExtraPalette.BgToken, ExtraPalette.LineStrong, 1.2);
        }

        // 注释卡。
        foreach (var note in model.Notes)
        {
            var lines = ExtraText.Wrap(note.Text, 210, 12);
            var boxWidth = 220;
            var boxHeight = lines.Count * 17 + 14;
            var x = Math.Min(X(note.Evolution), width - marginR - boxWidth);
            var y = Math.Min(Math.Max(Y(note.Visibility), marginT + 6), height - marginB - boxHeight);
            svg.Rect(x, y, boxWidth, boxHeight, ExtraPalette.GroupFill, ExtraPalette.GroupStroke, 1, rx: 8);
            for (var i = 0; i < lines.Count; i++)
                svg.Text(x + 10, y + 20 + i * 17, lines[i], ExtraPalette.TextSec, 12, anchor: "start");
        }

        // 组件/锚点：圆点 + 标签（offset 支持），锚点用更大实心点。
        foreach (var c in model.Components)
        {
            var x = X(c.Evolution);
            var y = Y(c.Visibility);
            if (c.IsAnchor)
            {
                svg.Ellipse(x, y, 9, 9, ExtraPalette.Text, ExtraPalette.Text, 1);
            }
            else
            {
                svg.Ellipse(x, y, 6, 6, ExtraPalette.Text, ExtraPalette.Text, 1);
            }

            var labelDx = c.LabelOffset?.Dx ?? 12;
            var labelDy = c.LabelOffset?.Dy ?? -14;
            svg.Text(x + labelDx, y + labelDy, c.Name, ExtraPalette.Text, 13, c.IsAnchor ? 600 : 400, anchor: "start");
            if (c.Annotation is not null)
                svg.Text(x + labelDx, y + labelDy + 15, c.Annotation, ExtraPalette.TextMuted, 11, anchor: "start");
        }

        return svg.Build(width, height);
    }

    private static ExtraSvgBuilder.ArrowKind ArrowFrom(Link link) => link.Kind switch
    {
        "+<>" => ExtraSvgBuilder.ArrowKind.Cross,
        _ => ExtraSvgBuilder.ArrowKind.Open,
    };

    private sealed record Link(string From, string To, string? Label, bool Plus, string Kind);

    private sealed record Evolve(string Name, double Evolution);

    private sealed record Note(string Text, double Visibility, double Evolution);

    private sealed record Model(string? Title, double Width, double Height, List<string> StageLabels,
        List<Component> Components, List<Link> Links, List<Evolve> Evolutions, List<Note> Notes);

    private static Model Parse(string source)
    {
        string? title = null;
        var width = 900d;
        var height = 500d;
        var stageLabels = new List<string> { "Genesis", "Custom Built", "Product (+Rent)", "Commodity" };
        var components = new List<Component>();
        var links = new List<Link>();
        var evolutions = new List<Evolve>();
        var notes = new List<Note>();
        var seenNames = new HashSet<string>(StringComparer.Ordinal);

        foreach (var raw in source.Split('\n').Skip(1))
        {
            var line = raw.Trim().TrimEnd('\r');
            if (line.Length == 0 || line.StartsWith("%%")) continue;

            if (title is null && line.StartsWith("title ", StringComparison.OrdinalIgnoreCase))
            {
                title = line["title ".Length..].Trim();
                continue;
            }
            var size = Regex.Match(line, @"^size\s*\[\s*([\d.]+)\s*,\s*([\d.]+)\s*\]$", RegexOptions.IgnoreCase);
            if (size.Success)
            {
                width = float.Parse(size.Groups[1].Value, CultureInfo.InvariantCulture);
                height = float.Parse(size.Groups[2].Value, CultureInfo.InvariantCulture);
                continue;
            }
            var evolution = Regex.Match(line, @"^evolution\s+(.+)$", RegexOptions.IgnoreCase);
            if (evolution.Success)
            {
                // 自定义阶段名：Genesis / Concept -> ...（@0.2 宽度标注剥掉，仅取展示名前半）。
                var names = evolution.Groups[1].Value
                    .Split("->", StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries)
                    .Select(s => s.Split('@')[0].Split('/')[0].Trim())
                    .ToList();
                if (names.Count == 4) stageLabels = names;
                continue;
            }
            var anchor = Regex.Match(line, @"^anchor\s+(?<name>.+?)\s*\[\s*(?<v>[\d.]+)\s*,\s*(?<e>[\d.]+)\s*\]", RegexOptions.IgnoreCase);
            if (anchor.Success)
            {
                AddComponent(components, seenNames, anchor.Groups["name"].Value.Trim(), double.Parse(anchor.Groups["v"].Value, CultureInfo.InvariantCulture),
                    double.Parse(anchor.Groups["e"].Value, CultureInfo.InvariantCulture), isAnchor: true, annotation: null, labelOffset: null);
                continue;
            }
            var note = Regex.Match(line, @"^note\s+""(?<text>.*?)""\s*\[\s*(?<v>[\d.]+)\s*,\s*(?<e>[\d.]+)\s*\]", RegexOptions.IgnoreCase);
            if (note.Success)
            {
                notes.Add(new Note(note.Groups["text"].Value,
                    double.Parse(note.Groups["v"].Value, CultureInfo.InvariantCulture),
                    double.Parse(note.Groups["e"].Value, CultureInfo.InvariantCulture)));
                continue;
            }
            var evolve = Regex.Match(line, @"^evolve\s+(?<name>.+?)\s+(?<e>[\d.]+)\s*$", RegexOptions.IgnoreCase);
            if (evolve.Success)
            {
                evolutions.Add(new Evolve(evolve.Groups["name"].Value.Trim(),
                    double.Parse(evolve.Groups["e"].Value, CultureInfo.InvariantCulture)));
                continue;
            }
            var component = Regex.Match(line,
                @"^component\s+(?<name>.+?)\s*\[\s*(?<v>[\d.]+)\s*,\s*(?<e>[\d.]+)\s*\]\s*(?<tail>.*)$",
                RegexOptions.IgnoreCase);
            if (component.Success)
            {
                var tail = component.Groups["tail"].Value;
                (int, int)? labelOffset = null;
                var offset = Regex.Match(tail, @"label\s*\[\s*(?<x>-?[\d.]+)\s*,\s*(?<y>-?[\d.]+)\s*\]");
                if (offset.Success)
                    labelOffset = (int.Parse(offset.Groups["x"].Value), int.Parse(offset.Groups["y"].Value));
                string? annotation = null;
                var paren = Regex.Match(tail, @"\(\s*(?<a>inertia|build|buy|outsource|market)\s*\)", RegexOptions.IgnoreCase);
                if (paren.Success) annotation = paren.Groups["a"].Value.ToLowerInvariant();
                var name = component.Groups["name"].Value.Trim();
                if (name.StartsWith('"') && name.EndsWith('"') && name.Length >= 2) name = name[1..^1];
                AddComponent(components, seenNames, name, double.Parse(component.Groups["v"].Value, CultureInfo.InvariantCulture),
                    double.Parse(component.Groups["e"].Value, CultureInfo.InvariantCulture), isAnchor: false, annotation, labelOffset);
                continue;
            }

            // 关联线：A -> B / A +> B / A +<> B / A +'label'> B / A -> "label" -> B 链式拆分。
            foreach (var (from, to, label, kind) in SplitLinks(line))
            {
                links.Add(new Link(from, to, label, kind.StartsWith('+'), kind));
            }
        }

        if (components.Count == 0) throw new FormatException("wardley map needs at least one component or anchor.");
        return new Model(title, width, height, stageLabels, components, links, evolutions, notes);
    }

    private static void AddComponent(List<Component> components, HashSet<string> seen,
        string name, double v, double e, bool isAnchor, string? annotation, (int, int)? labelOffset)
    {
        if (!seen.Add(name)) return;
        components.Add(new Component(name, Math.Clamp(v, 0, 1), Math.Clamp(e, 0, 1), isAnchor, annotation, labelOffset));
    }

    /// <summary>链式关联拆分：按箭头记号切块，产出相邻对的箭头类型与标签。</summary>
    private static IEnumerable<(string From, string To, string? Label, string Kind)> SplitLinks(string line)
    {
        var pattern = new Regex(@"\s*(?<arrow>\+<>|\+'[^']*'>|->|\+>)\s*");
        var matches = pattern.Matches(line);
        if (matches.Count == 0) yield break;

        var index = 0;
        string? pendingLabel = null;
        var nodes = new List<(string Name, string? Label)>();
        foreach (var match in matches.Cast<Match>())
        {
            var node = line[index..match.Index].Trim();
            nodes.Add((node, pendingLabel));
            pendingLabel = ExtractLabel(match.Value);
            index = match.Index + match.Length;
        }
        nodes.Add((line[index..].Trim(), pendingLabel));

        for (var i = 0; i + 1 < nodes.Count; i++)
        {
            if (nodes[i].Name.Length == 0 || nodes[i + 1].Name.Length == 0) continue;
            yield return (Unquote(nodes[i].Name), Unquote(nodes[i + 1].Name), nodes[i].Label, matches[i].Groups["arrow"].Value.Trim());
        }
    }

    private static string? ExtractLabel(string arrow)
    {
        var quoted = Regex.Match(arrow, @"'(?<l>[^']*)'");
        return quoted.Success ? quoted.Groups["l"].Value : null;
    }

    private static string Unquote(string text) => text.StartsWith('"') && text.EndsWith('"') && text.Length >= 2 ? text[1..^1] : text;
}
