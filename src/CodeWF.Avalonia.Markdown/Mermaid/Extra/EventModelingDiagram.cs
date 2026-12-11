using System.Text.RegularExpressions;

using Mermaider.Models;

using MermaidRenderOptions = Mermaider.Models.RenderOptions;

namespace CodeWF.Avalonia.Markdown.Mermaid.Extra;

/// <summary>事件建模（eventmodeling / event-modeling）：tf/rf 语句按时间帧号成列，
/// 列内按 UI → Command → Event → Processor → ReadModel 的惯用纵向次序排布；
/// data 块渲染为盒下数据卡，[[Ref]] 引用同名数据；rmo ->> N 画回读虚线；
/// resetframe 列以「reset」标旗 + 加大列距分隔。</summary>
internal static class EventModelingDiagram
{
    private enum BoxKind { Ui, Cmd, Evt, Pcr, Rmo }

    private sealed record Statement(bool IsReset, int Number, BoxKind Kind, string Name, string? DataRef, List<(string Key, string Value)> Fields, int[]? Reads);

    private sealed record Model(List<Statement> Statements, Dictionary<string, List<(string Key, string Value)>> DataBlocks);

    private static readonly BoxKind[] SlotOrder = [BoxKind.Ui, BoxKind.Cmd, BoxKind.Evt, BoxKind.Pcr, BoxKind.Rmo];

    public static string Render(string source, MermaidRenderOptions options)
    {
        var model = Parse(source);
        var palette = ExtraPalette.From(options);
        var svg = new ExtraSvgBuilder();

        const float boxWidth = 196, boxHeader = 30, margin = 28, columnGap = 96;
        const float slotTops = 84, slotStep = 128;

        var columns = model.Statements
            .GroupBy(s => s.Number)
            .OrderBy(g => g.Key)
            .Select(g => g.ToList())
            .ToList();

        // 数据源合并：显式 data 块优先，其次语句内联 fields。
        var dataFor = new Dictionary<Statement, List<(string Key, string Value)>>();
        foreach (var statement in model.Statements)
        {
            if (statement.DataRef is { } reference && model.DataBlocks.TryGetValue(reference, out var block)) dataFor[statement] = block;
            else if (statement.Fields.Count > 0) dataFor[statement] = statement.Fields;
        }

        // 列位置：reset 列前加大间距并插标旗。
        var columnX = new List<float>();
        var resetFlags = new List<bool>();
        var x = margin;
        foreach (var column in columns)
        {
            var isReset = column.Any(s => s.IsReset);
            if (isReset) x += 36;
            columnX.Add(x);
            resetFlags.Add(isReset);
            x += boxWidth + columnGap;
        }
        // 高度按实际占用收口：固定五槽会把空槽位也留白（样例通常只用到 UI/CMD/EVT 三槽）。
        var width = x - columnGap + margin;
        var maxBottom = 40 + slotTops;

        // 列顶帧号标签 + reset 标旗。
        for (var c = 0; c < columns.Count; c++)
        {
            svg.Text(columnX[c] + boxWidth / 2, 26, $"#{columns[c][0].Number:D2}", ExtraPalette.TextSec, 12, 600);
            if (resetFlags[c])
            {
                svg.Rect(columnX[c] - 46, 14, 40, 20, ExtraPalette.GroupHdr, ExtraPalette.GroupStroke, 1, rx: 10);
                svg.Text(columnX[c] - 26, 28, "reset", ExtraPalette.TextMuted, 11);
            }
        }

        var boxTop = new Dictionary<Statement, float>();
        var boxBottom = new Dictionary<Statement, float>();
        for (var c = 0; c < columns.Count; c++)
        {
            foreach (var statement in columns[c].OrderBy(s => Array.IndexOf(SlotOrder, s.Kind)))
            {
                var slot = slotTops + Array.IndexOf(SlotOrder, statement.Kind) * slotStep;
                var color = palette.DataTypes[(int)statement.Kind % palette.DataTypes.Length];

                // 盒体：类型色淡底 + 类型色描边（与其他家族的 tint 视觉权重一致）。
                svg.Rect(columnX[c], slot, boxWidth, boxHeader, color, "none", 0, rx: 6, opacity: 0.16);
                svg.Rect(columnX[c], slot, boxWidth, boxHeader, "none", color, 1.25, rx: 6);
                svg.Text(columnX[c] + 10, slot + 20, KindLabel(statement.Kind), color, 11, 600, anchor: "start");
                svg.Text(columnX[c] + boxWidth - 10, slot + 20,
                    ExtraText.Ellipsize(statement.Name, boxWidth - 62, 12, 600), ExtraPalette.Text, 12, 600, anchor: "end");

                var bottom = slot + boxHeader;
                if (dataFor.TryGetValue(statement, out var fields))
                {
                    var shown = fields.Take(6).ToList();
                    var cardHeight = shown.Count * 17 + 12;
                    svg.Rect(columnX[c] + 8, bottom + 8, boxWidth - 16, cardHeight, ExtraPalette.GroupFill, ExtraPalette.GroupStroke, 1, rx: 6);
                    for (var i = 0; i < shown.Count; i++)
                        svg.Text(columnX[c] + 16, bottom + 24 + i * 17,
                            ExtraText.Ellipsize($"{shown[i].Key}: {shown[i].Value}", boxWidth - 30, 11),
                            ExtraPalette.TextSec, 11, anchor: "start");
                    bottom += 8 + cardHeight;
                }
                boxTop[statement] = slot;
                boxBottom[statement] = bottom;
                maxBottom = Math.Max(maxBottom, bottom);
            }
        }

        // 帧间顺序箭头：取相邻列各自最低盒的中线，水平连。
        for (var c = 0; c + 1 < columns.Count; c++)
        {
            var fromY = MidY(columns[c]);
            var toY = MidY(columns[c + 1]);
            var startX = columnX[c] + boxWidth;
            var endX = columnX[c + 1];
            var midX = (startX + endX) / 2;
            var y = Math.Max(fromY, toY);
            svg.Path($"M {F(startX)} {F(fromY)} C {F(midX)} {F(fromY)} {F(midX)} {F(toY)} {F(endX - 9)} {F(toY)}",
                "none", ExtraPalette.LineStrong, 1.5);
            var angle = Math.Atan2(0, 1);
            DrawArrow(svg, endX, toY, angle, ExtraPalette.LineStrong);
        }

        // rmo 回读：虚线从 rmo 盒顶出，走到目标列盒左侧。
        foreach (var statement in model.Statements.Where(s => s.Reads is { }))
        {
            var targetNumbers = statement.Reads!;
            var fromBoxX = columnX[columns.FindIndex(c => c.Contains(statement))] + boxWidth / 2;
            var fromY = boxTop[statement] - 4;
            foreach (var number in targetNumbers)
            {
                var targetColumn = columns.FindIndex(c => c[0].Number == number);
                if (targetColumn < 0) continue;
                var target = columns[targetColumn].OrderBy(s => Array.IndexOf(SlotOrder, s.Kind)).First();
                var toX = columnX[targetColumn] - 4;
                var toY = boxTop[target] + 14;
                svg.Path($"M {F(fromBoxX)} {F(fromY)} L {F(fromBoxX)} {F(fromY - 26)} L {F(toX - 14)} {F(toY - 26)} L {F(toX - 14)} {F(toY)}",
                    "none", ExtraPalette.AccentToken, 1.2, dash: "4 4");
                DrawArrow(svg, toX, toY, Math.Atan2(1, 0), ExtraPalette.AccentToken);
            }
        }

        return svg.Build(width, Math.Max(maxBottom + 30, 140));

        float MidY(List<Statement> column)
        {
            var reference = column.OrderByDescending(s => Array.IndexOf(SlotOrder, s.Kind)).First();
            return (boxTop[reference] + boxBottom[reference]) / 2;
        }
    }

    private static void DrawArrow(ExtraSvgBuilder svg, double x, double y, double angle, string stroke)
    {
        const double size = 8;
        var w1 = (x - size * Math.Cos(angle - 0.44), y - size * Math.Sin(angle - 0.44));
        var w2 = (x - size * Math.Cos(angle + 0.44), y - size * Math.Sin(angle + 0.44));
        svg.Polygon($"{F(w1.Item1)},{F(w1.Item2)} {F(x)},{F(y)} {F(w2.Item1)},{F(w2.Item2)}", stroke, stroke, 1);
    }

    private static string F(double value) => value.ToString("0.##", System.Globalization.CultureInfo.InvariantCulture);

    private static string KindLabel(BoxKind kind) => kind switch
    {
        BoxKind.Ui => "UI",
        BoxKind.Cmd => "CMD",
        BoxKind.Evt => "EVT",
        BoxKind.Pcr => "PCR",
        _ => "RMO",
    };

    private static Model Parse(string source)
    {
        var statements = new List<Statement>();
        var dataBlocks = new Dictionary<string, List<(string Key, string Value)>>(StringComparer.Ordinal);
        var statementPattern = new Regex(
            @"^(?<frame>tf|rf|timeframe|resetframe)\s+(?<num>\d+)\s+(?<type>\w+)\s+(?<name>[\w.\-]+)\s*(?<tail>.*)$",
            RegexOptions.Compiled);
        var dataPattern = new Regex(
            @"^data\s+(?<name>[\w.\-]+)\s*\{\s*$", RegexOptions.Compiled);
        var readsPattern = new Regex(@"->>\s*(?<num>\d+)");

        string? collectingData = null;
        var pendingFields = new List<(string Key, string Value)>();

        foreach (var raw in source.Split('\n').Skip(1))
        {
            var line = raw.TrimEnd('\r');
            var trimmed = line.Trim();
            if (trimmed.Length == 0) continue;

            if (collectingData is not null)
            {
                if (trimmed.StartsWith("}"))
                {
                    dataBlocks[collectingData] = pendingFields;
                    collectingData = null;
                    pendingFields = [];
                    continue;
                }
                var field = trimmed.Split(':', 2);
                if (field.Length == 2) pendingFields.Add((field[0].Trim(), field[1].Trim().Trim('\'')));
                continue;
            }

            var data = dataPattern.Match(trimmed);
            if (data.Success)
            {
                collectingData = data.Groups["name"].Value;
                pendingFields = [];
                continue;
            }

            var statement = statementPattern.Match(trimmed);
            if (!statement.Success) continue;
            if (!TryKind(statement.Groups["type"].Value, out var kind)) continue;

            var tail = statement.Groups["tail"].Value;
            string? dataRef = null;
            var reference = Regex.Match(tail, @"\[\[(?<r>[\w.\-]+)\]\]");
            if (reference.Success) dataRef = reference.Groups["r"].Value;
            var inlineFields = new List<(string Key, string Value)>();
            var inline = Regex.Match(tail, @"\{(?<body>[^}]*)\}");
            if (inline.Success)
                foreach (var part in inline.Groups["body"].Value.Split(',', ';'))
                {
                    var kv = part.Split(':', 2);
                    if (kv.Length == 2 && kv[0].Trim().Length > 0)
                        inlineFields.Add((kv[0].Trim(), kv[1].Trim().Trim('\'')));
                }
            int[]? reads = null;
            if (kind == BoxKind.Rmo && readsPattern.IsMatch(tail))
                reads = readsPattern.Matches(tail).Select(m => int.Parse(m.Groups["num"].Value)).ToArray();

            statements.Add(new Statement(
                statement.Groups["frame"].Value is "rf" or "resetframe",
                int.Parse(statement.Groups["num"].Value),
                kind,
                statement.Groups["name"].Value,
                dataRef,
                inlineFields,
                reads));
        }

        if (statements.Count == 0) throw new FormatException("eventmodeling needs at least one tf/rf statement.");
        return new Model(statements, dataBlocks);
    }

    private static bool TryKind(string text, out BoxKind kind)
    {
        kind = text.ToLowerInvariant() switch
        {
            "ui" => BoxKind.Ui,
            "cmd" or "command" => BoxKind.Cmd,
            "evt" or "event" => BoxKind.Evt,
            "pcr" or "processor" => BoxKind.Pcr,
            "rmo" or "readmodel" => BoxKind.Rmo,
            _ => BoxKind.Ui,
        };
        return text.ToLowerInvariant() is "ui" or "cmd" or "command" or "evt" or "event" or "pcr" or "processor" or "rmo" or "readmodel";
    }
}
