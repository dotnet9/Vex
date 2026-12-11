using System.Text.RegularExpressions;

using Mermaider.Models;

using MermaidRenderOptions = Mermaider.Models.RenderOptions;

namespace CodeWF.Avalonia.Markdown.Mermaid.Extra;

/// <summary>ZenUML 时序图（zenuml）：参与者声明（@Actor/@Database 注记、as 别名）、
/// 异步箭头消息（A->B: 文案）、同步方法调用（A.method() { 嵌套 }，画激活条）、
/// new 创建（参与者列中段落位）、@return 虚线回执、fragment 框（if(cond)/else、
/// opt、while、par）。注释 // 与 **粗体** 记号容忍剥离。</summary>
internal static class ZenUmlDiagram
{
    internal enum ParticipantKind { Normal, Actor, Database, Boundary }

    internal sealed record Participant(string Id, string Name, ParticipantKind Kind);

    internal abstract record Statement;

    internal sealed record Message(string From, string To, string Text, bool Dashed) : Statement;

    internal sealed record CreateCall(string Participant, string Text) : Statement;

    internal sealed record MethodCall(string Participant, string Text, List<Statement> Children) : Statement;

    internal sealed record Fragment(string Kind, string Condition, List<Statement> Children, List<Statement>? ElseChildren) : Statement;

    public static string Render(string source, MermaidRenderOptions options)
    {
        var (title, participants, statements) = Parse(source);
        var palette = ExtraPalette.From(options);
        var svg = new ExtraSvgBuilder();

        const float headerH = 46;
        const float margin = 30;
        var titleBand = title is null ? 0 : 36;
        const float rowStep = 42;

        // 列宽与中心：按参与者名宽度。
        var widths = participants.Select(p => Math.Max(112, ExtraText.Measure(p.Name, 13, 600) + 28)).ToList();
        var centers = new List<double>();
        var offset = (double)margin;
        foreach (var columnWidth in widths)
        {
            centers.Add(offset + columnWidth / 2);
            offset += columnWidth + 26;
        }
        var columnByIndex = participants.Select((p, i) => (p.Id, i))
            .ToDictionary(kv => kv.Id, kv => kv.i, StringComparer.Ordinal);
        double X(string id) => columnByIndex.TryGetValue(id, out var i) ? centers[i] : centers.LastOrDefault();

        // 语句层先行绘制，返回内容高度；随后补绘标题/头部/生命线（同 builder 顺序即文档序）。
        var usedHeight = RenderStatements(statements, headerH + titleBand + 26, 0);
        if (title is not null) svg.Text(offset / 2, 24, title, ExtraPalette.Text, 15, 600);
        for (var i = 0; i < participants.Count; i++)
        {
            var w = widths[i];
            var x = centers[i];
            var kind = participants[i].Kind;
            svg.Rect(x - w / 2, titleBand + 12, w, headerH - 12, ExtraPalette.NodeFill, ExtraPalette.NodeStroke, 1.25, rx: 8);
            svg.Text(x, titleBand + 12 + (headerH - 12) / 2 + 5, participants[i].Name, ExtraPalette.Text, 13, 600);
            if (kind != ParticipantKind.Normal)
                svg.Text(x, titleBand + 12 + headerH - 3, kind.ToString().ToLowerInvariant(), ExtraPalette.TextMuted, 10);
            svg.Line(x, titleBand + headerH, x, titleBand + headerH + usedHeight + 18, ExtraPalette.LineSoft, 1, dash: "4 5");
        }

        var width = offset - 26 + margin;
        var height = titleBand + headerH + usedHeight + 46;
        return svg.Build(width, height);

        double RenderStatements(List<Statement> items, double y, int depth, string? caller = null)
        {
            var activationOffsets = new Dictionary<string, int>(StringComparer.Ordinal);
            foreach (var item in items) y = RenderOne(item, y, depth, caller);
            return y;

            double RenderOne(Statement statement, double y, int depth, string? caller)
            {
                switch (statement)
                {
                    case Message message:
                    {
                        var fromX = X(message.From);
                        var toX = X(message.To);
                        var startDepth = activationOffsets.TryGetValue(message.From, out var sd) ? sd : 0;
                        var endDepth = activationOffsets.TryGetValue(message.To, out var ed) ? ed : 0;
                        var sx = fromX + (fromX < toX ? 6 + startDepth * 12 : -6 - startDepth * 12);
                        var ex = toX + (fromX < toX ? -6 - endDepth * 12 : 6 + endDepth * 12);
                        svg.Edge(sx, y, ex, y, message.Dashed ? ExtraPalette.LineStrong : ExtraPalette.AccentToken,
                            1.5, message.Dashed ? "5 4" : null);
                        svg.EdgeLabel((sx + ex) / 2, y - 8, message.Text, ExtraPalette.TextSec, ExtraPalette.BgToken);
                        return y + rowStep;
                    }
                    case CreateCall create:
                    {
                        var x = X(create.Participant);
                        var w = widths[columnByIndex.TryGetValue(create.Participant, out var i) ? i : participants.Count - 1];
                        svg.Rect(x - w / 2, y, w, headerH - 12, ExtraPalette.AccentFill, ExtraPalette.AccentStroke, 1.25, rx: 8);
                        svg.Text(x, y + (headerH - 12) / 2 + 5, create.Participant, ExtraPalette.AccentText, 13, 600);
                        svg.Text(x + w / 2 + 8, y + (headerH - 12) / 2 + 5, create.Text, ExtraPalette.TextMuted, 11, anchor: "start");
                        return y + headerH + 10;
                    }
                    case MethodCall call:
                    {
                        var x = X(call.Participant);
                        var barOffset = activationOffsets.TryGetValue(call.Participant, out var known) ? known : 0;
                        activationOffsets[call.Participant] = barOffset + 1;
                        // 他人块内的方法调用 = 调用者→被调者的同步箭头（ZenUML 语义），自调用只有文字。
                        if (caller is not null && caller != call.Participant)
                        {
                            var fromX = X(caller);
                            var sx = fromX + (fromX < x ? 6 : -6);
                            var ex = x + (fromX < x ? -6 - barOffset * 12 : 6 + barOffset * 12);
                            svg.Edge(sx, y + 8, ex, y + 8, ExtraPalette.AccentToken, 1.5);
                        }
                        svg.Text(x + 18 + barOffset * 12, y + 22, call.Text, ExtraPalette.Text, 12, 600, anchor: "start");
                        var inner = RenderStatements(call.Children, y + 44, depth + 1, call.Participant);
                        svg.Rect(x - 5 + barOffset * 12, y + 26, 10, Math.Max(inner - y, 30), ExtraPalette.AccentFill,
                            ExtraPalette.AccentStroke, 1, rx: 2);
                        activationOffsets[call.Participant] = barOffset;
                        return Math.Max(inner, y + 60);
                    }
                    case Fragment fragment:
                    {
                        var span = FragmentSpan(fragment);
                        var left = span.Count == 0 ? centers.First() : span.Min(id => X(id)) - widths[columnByIndex.GetValueOrDefault(span[0], 0)] / 2;
                        var right = span.Count == 0 ? centers.Last() : span.Max(id => X(id)) + widths[columnByIndex.GetValueOrDefault(span[^1], 0)] / 2;
                        var frameTop = y;
                        var inner = RenderStatements(fragment.Children, y + 36, depth, caller);
                        double elseBottom = inner;
                        if (fragment.ElseChildren is { Count: > 0 } elseChildren)
                        {
                            svg.Line(left - 10, inner + 8, right + 10, inner + 8, ExtraPalette.LineSoft, 1, dash: "4 4");
                            svg.Text(left - 2, inner + 25, "else", ExtraPalette.TextSec, 11, 600, anchor: "start");
                            elseBottom = RenderStatements(elseChildren, inner + 32, depth, caller);
                        }
                        var frameHeight = Math.Max(elseBottom, inner) - frameTop + 10;
                        // 描边框后画：不遮挡子内容；fill=none 走 Rect 的 none 描边。
                        svg.Rect(left - 12, frameTop, right - left + 24, frameHeight, "none", ExtraPalette.GroupStroke, 1.25, rx: 6);
                        svg.Rect(left - 12, frameTop, 44 + 12, 22, ExtraPalette.GroupHdr, ExtraPalette.GroupStroke, 1, rx: 6);
                        svg.Text(left - 4, frameTop + 16, fragment.Kind, ExtraPalette.TextSec, 11, 600, anchor: "start");
                        if (fragment.Condition.Length > 0)
                            svg.Text(left + 48, frameTop + 16, ExtraText.Ellipsize(fragment.Condition, (float)(right - left - 46), 11),
                                ExtraPalette.TextMuted, 11, anchor: "start");
                        return frameTop + frameHeight + 16;
                    }
                    default:
                        return y;
                }
            }

            List<string> FragmentSpan(Statement statement)
            {
                var ids = new List<string>();
                Collect(statement);
                return ids.Distinct().ToList();

                void Collect(Statement item)
                {
                    switch (item)
                    {
                        case Message message: ids.Add(message.From); ids.Add(message.To); break;
                        case MethodCall call: ids.Add(call.Participant); call.Children.ForEach(Collect); break;
                        case CreateCall create: ids.Add(create.Participant); break;
                        case Fragment fragment:
                            fragment.Children.ForEach(Collect);
                            fragment.ElseChildren?.ForEach(Collect);
                            break;
                    }
                }
            }
        }
    }

    private static (string? Title, List<Participant> Participants, List<Statement> Statements) Parse(string source)
    {
        string? title = null;
        var pendingReturn = false; // @return 独立行标志：作用于紧随其后的一条消息
        var participants = new List<Participant>();
        var byId = new Dictionary<string, int>(StringComparer.Ordinal);
        var statements = new List<Statement>();

        // 双轨栈：语句列表栈 + 所属 fragment 栈（`} else {` 需要切到 if 片段的 ElseChildren）。
        var listStack = new List<List<Statement>> { statements };
        var ownerStack = new List<Fragment?> { null };

        void Declare(string id, string? name, ParticipantKind kind)
        {
            if (byId.ContainsKey(id))
            {
                if (name is not null) participants[byId[id]] = participants[byId[id]] with { Name = name };
                return;
            }
            byId[id] = participants.Count;
            participants.Add(new Participant(id, name ?? id, kind));
        }

        static ParticipantKind Annotate(string text) => text switch
        {
            var t when t.Contains("@Actor", StringComparison.Ordinal) => ParticipantKind.Actor,
            var t when t.Contains("@Database", StringComparison.Ordinal) => ParticipantKind.Database,
            var t when t.Contains("@Boundary", StringComparison.Ordinal) => ParticipantKind.Boundary,
            _ => ParticipantKind.Normal,
        };

        var callPattern = new Regex(@"^(?<id>[\w.\-]+)\.(?<method>\w+)\s*\((?<args>[^)]*)\)\s*(?<open>\{)?\s*$");
        var newPattern = new Regex(@"^new\s+(?<id>[\w.\-]+)\s*(?:\((?<args>[^)]*)\))?\s*$");
        var messagePattern = new Regex(@"^(?<from>[\w.\-]+)\s*->>?\s*(?<to>[\w.\-]+)\s*:\s*(?<text>.+)$");
        var elsePattern = new Regex(@"^}\s*else\s*\{$|^else\s*\{$");

        var sourceLines = source.Split('\n');
        for (var i = 1; i < sourceLines.Length; i++)
        {
            var raw = sourceLines[i].TrimEnd('\r').Trim();
            if (raw.Length == 0 || raw.StartsWith("//")) continue;
            var line = Regex.Replace(raw, @"\*\*(?<b>[^*]+)\*\*", "${b}");
            var target = listStack[^1];

            if (title is null && line.StartsWith("title ", StringComparison.OrdinalIgnoreCase))
            {
                title = line["title ".Length..].Trim();
                continue;
            }

            // @return/@reply 可独立成行修饰紧随的消息（标志跨行保持），也可内联在同一行行首。
            if (line.StartsWith("@return", StringComparison.Ordinal) || line.StartsWith("@reply", StringComparison.Ordinal))
            {
                pendingReturn = true;
                continue;
            }
            var returnAnnotated = pendingReturn;
            pendingReturn = false;

            if (line is "}" or "};")
            {
                if (listStack.Count > 1)
                {
                    listStack.RemoveAt(listStack.Count - 1);
                    ownerStack.RemoveAt(ownerStack.Count - 1);
                }
                continue;
            }
            if (elsePattern.IsMatch(line))
            {
                var owner = ownerStack[^1];
                if (owner is { } fragment && fragment.ElseChildren is { } elseList)
                {
                    listStack[^1] = elseList; // 后续语句进 else 分支
                }
                continue;
            }

            var ifMatch = Regex.Match(line, @"^(?<kind>if|while|opt|par)\s*(?:\(\s*(?<cond>[^)]*)\s*\))?\s*\{\s*$");
            if (ifMatch.Success)
            {
                var children = new List<Statement>();
                List<Statement>? elseChildren = ifMatch.Groups["kind"].Value == "if" ? [] : null;
                var fragment = new Fragment(ifMatch.Groups["kind"].Value,
                    ifMatch.Groups["cond"].Success ? ifMatch.Groups["cond"].Value : string.Empty, children, elseChildren);
                target.Add(fragment);
                listStack.Add(children);
                ownerStack.Add(fragment);
                continue;
            }

            var message = messagePattern.Match(line);
            if (message.Success)
            {
                var from = message.Groups["from"].Value;
                var to = message.Groups["to"].Value;
                Declare(from, null, ParticipantKind.Normal);
                Declare(to, null, ParticipantKind.Normal);
                target.Add(new Message(from, to, message.Groups["text"].Value.Trim(), returnAnnotated));
                continue;
            }

            var create = newPattern.Match(line);
            if (create.Success)
            {
                var id = create.Groups["id"].Value;
                Declare(id, null, ParticipantKind.Normal);
                target.Add(new CreateCall(id, $"new {id}({create.Groups["args"].Value.Trim()})"));
                continue;
            }

            var call = callPattern.Match(line);
            if (call.Success)
            {
                var id = call.Groups["id"].Value;
                Declare(id, null, Annotate(string.Empty));
                var text = $"{id}.{call.Groups["method"].Value}({call.Groups["args"].Value.Trim()})";
                if (call.Groups["open"].Success)
                {
                    var children = new List<Statement>();
                    target.Add(new MethodCall(id, text, children));
                    listStack.Add(children);
                    ownerStack.Add(null);
                }
                else
                {
                    target.Add(new MethodCall(id, text, []));
                }
                continue;
            }

            // 参与者声明行：Id / Id as Name / @Actor Id。
            var decl = Regex.Match(line, @"^(?<anno>@\w+\s+)?(?<id>[\w.\-]+)(?:\s+as\s+(?<name>.+))?$");
            if (decl.Success && !line.Contains('(') && !line.Contains("->"))
            {
                Declare(decl.Groups["id"].Value,
                    decl.Groups["name"].Success && decl.Groups["name"].Value.Length > 0 ? decl.Groups["name"].Value.Trim() : null,
                    Annotate(decl.Groups["anno"].Success ? decl.Groups["anno"].Value : string.Empty));
            }
        }

        if (participants.Count == 0) throw new FormatException("zenuml needs participants or messages.");
        return (title, participants, statements);
    }
}
