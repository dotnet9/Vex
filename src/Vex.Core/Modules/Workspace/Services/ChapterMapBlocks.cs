using System.Globalization;

namespace Vex.Modules.Workspace.Services;

public sealed class ChapterMapBlock
{
    public string Kind { get; }
    public string Plain { get; }
    public string Raw { get; }
    public int Line { get; }
    public int EndLine { get; }
    public int Level { get; }
    public int Indent { get; }
    public bool? Checked { get; }
    public string Language { get; }
    public string AlertKind { get; }
    public string Label { get; }

    internal ChapterMapBlock(string kind, string plain, string raw, int line, int endLine,
        int level = 0, int indent = 0, bool? checkedState = null, string language = "", string alertKind = "", string label = "")
    {
        Kind = kind;
        Plain = plain;
        Raw = raw;
        Line = line;
        EndLine = endLine;
        Level = level;
        Indent = indent;
        Checked = checkedState;
        Language = language;
        AlertKind = alertKind;
        Label = label;
    }
}

public static class ChapterMapBlocks
{
    public static IReadOnlyList<ChapterMapBlock> Parse(string markdown)
    {
        var normalized = markdown.Replace("\r\n", "\n").Replace("\r", "\n");
        var lines = normalized.Split('\n');
        var blocks = new List<ChapterMapBlock>();
        var index = 0;
        while (index < lines.Length)
        {
            var line = lines[index];
            if (string.IsNullOrWhiteSpace(line))
            {
                index++;
                continue;
            }
            if (index == 0 && line.Trim() == "---")
            {
                var closing = -1;
                var metaLines = new List<string>();
                for (var probe = 1; probe < lines.Length; probe++)
                {
                    var trimmed = lines[probe].Trim();
                    if (trimmed == "---" || trimmed == "...")
                    {
                        closing = probe;
                        break;
                    }
                    metaLines.Add(lines[probe]);
                }
                if (closing > 0)
                {
                    blocks.Add(new ChapterMapBlock("frontmatter", string.Join(" ", metaLines), string.Join("\n", metaLines), 1, closing + 1, label: "meta"));
                    index = closing + 1;
                    continue;
                }
            }
            var component = System.Text.RegularExpressions.Regex.Match(
                line, @"^\s*<(details|think)(\s|>)", System.Text.RegularExpressions.RegexOptions.IgnoreCase);
            if (component.Success)
            {
                var tag = component.Groups[1].Value;
                var close = new System.Text.RegularExpressions.Regex(
                    $"</\\s*{tag}\\s*>", System.Text.RegularExpressions.RegexOptions.IgnoreCase);
                var componentEnd = index;
                while (componentEnd < lines.Length && !close.IsMatch(lines[componentEnd]))
                {
                    componentEnd++;
                }
                if (componentEnd < lines.Length)
                {
                    blocks.Add(new ChapterMapBlock("paragraph", Plain(string.Join(" ", lines[index..(componentEnd + 1)])),
                        string.Join("\n", lines[index..(componentEnd + 1)]), index + 1, componentEnd + 1));
                    index = componentEnd + 1;
                    continue;
                }
            }
            var fence = FenceMarker(line);
            if (fence is { } marker)
            {
                var closingIndex = index + 1;
                while (closingIndex < lines.Length && !IsFenceClose(lines[closingIndex], marker))
                {
                    closingIndex++;
                }
                var language = line.Trim().Length > marker.Length ? line.Trim()[marker.Length..].Trim() : string.Empty;
                var end = closingIndex < lines.Length ? closingIndex : lines.Length - 1;
                blocks.Add(new ChapterMapBlock("code", string.Empty,
                    string.Join("\n", lines[(index + 1)..end]), index + 1, end + 1,
                    language: language, label: language.Length > 0 ? language : "text"));
                index = end + 1;
                continue;
            }
            if (line.Trim() == "$$")
            {
                var closingIndex = index + 1;
                while (closingIndex < lines.Length && lines[closingIndex].Trim() != "$$")
                {
                    closingIndex++;
                }
                var formula = string.Join(" ", lines[(index + 1)..Math.Min(closingIndex, lines.Length)]);
                var end = closingIndex < lines.Length ? closingIndex : lines.Length - 1;
                blocks.Add(new ChapterMapBlock("math", Plain(formula), formula, index + 1, end + 1, label: "math"));
                index = end + 1;
                continue;
            }
            if (Heading(line) is { } heading)
            {
                blocks.Add(new ChapterMapBlock("heading", Plain(heading.title), line, index + 1, index + 1,
                    level: heading.level));
                index++;
                continue;
            }
            if (index + 1 < lines.Length && SetextLevel(lines[index + 1]) is { } setextLevel)
            {
                blocks.Add(new ChapterMapBlock("heading", Plain(line), line + "\n" + lines[index + 1], index + 1, index + 2,
                    level: setextLevel));
                index += 2;
                continue;
            }
            if (IsRule(line))
            {
                blocks.Add(new ChapterMapBlock("rule", string.Empty, line, index + 1, index + 1));
                index++;
                continue;
            }
            if (ListItem(line) is { } list)
            {
                var runEnd = index;
                var nested = false;
                while (runEnd + 1 < lines.Length)
                {
                    var next = lines[runEnd + 1];
                    if (next.Trim().Length == 0) break;
                    var nextItem = ListItem(next);
                    if (nextItem.HasValue)
                    {
                        if (nextItem.Value.indent > 0) nested = true;
                        runEnd++;
                        continue;
                    }
                    if (Structural(lines, runEnd + 1) is null)
                    {
                        runEnd++;
                        continue;
                    }
                    break;
                }
                if (nested)
                {
                    blocks.Add(new ChapterMapBlock("list", Plain(string.Join(" ", lines[index..(runEnd + 1)]
                            .Select(item => ListItem(item)?.text ?? item.Trim()))),
                        string.Join("\n", lines[index..(runEnd + 1)]),
                        index + 1, runEnd + 1, indent: list.indent, checkedState: list.checkedState));
                    index = runEnd + 1;
                    continue;
                }
                var text = list.text;
                var endLine = index;
                while (endLine + 1 < lines.Length && lines[endLine + 1].Trim().Length > 0
                    && Structural(lines, endLine + 1) is null && lines[endLine + 1].StartsWith(' '))
                {
                    text += " " + lines[endLine + 1].Trim();
                    endLine++;
                }
                blocks.Add(new ChapterMapBlock("list", Plain(text), string.Join("\n", lines[index..(endLine + 1)]),
                    index + 1, endLine + 1, indent: list.indent, checkedState: list.checkedState));
                index = endLine + 1;
                continue;
            }
            if (line.TrimStart().StartsWith('>') || line.Trim().StartsWith("[!", StringComparison.OrdinalIgnoreCase))
            {
                var endLine = index;
                while (endLine + 1 < lines.Length && lines[endLine + 1].TrimStart().StartsWith('>'))
                {
                    endLine++;
                }
                while (endLine + 1 < lines.Length && lines[endLine + 1].Trim().Length > 0
                    && Structural(lines, endLine + 1) is null)
                {
                    endLine++;
                }
                var quote = string.Join(" ", lines[index..(endLine + 1)]
                    .Select(item => item.TrimStart().StartsWith('>') ? item.TrimStart()[1..].TrimStart() : item.Trim()));
                var alert = System.Text.RegularExpressions.Regex.Match(
                    quote, @"^\s*!((?i)note|tip|important|warning|caution|info)\]\s*");
                if (alert.Success)
                {
                    var kind = alert.Groups[1].Value.ToLowerInvariant();
                    blocks.Add(new ChapterMapBlock("alert", Plain(quote[(alert.Index + alert.Length)..]),
                        quote, index + 1, endLine + 1, alertKind: kind, label: kind.ToUpperInvariant()));
                }
                else
                {
                    blocks.Add(new ChapterMapBlock("quote", Plain(quote), quote, index + 1, endLine + 1));
                }
                index = endLine + 1;
                continue;
            }
            if (index + 1 < lines.Length && line.Contains('|') && System.Text.RegularExpressions.Regex.IsMatch(
                lines[index + 1], @"^\s*\|?\s*:?-{3,}"))
            {
                var endLine = index + 1;
                while (endLine + 1 < lines.Length && lines[endLine + 1].Contains('|') && lines[endLine + 1].Trim().Length > 0)
                {
                    endLine++;
                }
                var rows = endLine - index - 1;
                blocks.Add(new ChapterMapBlock("table", Plain(line.Replace("|", " · ")), string.Join("\n", lines[index..(endLine + 1)]),
                    index + 1, endLine + 1, label: "table " + rows.ToString(CultureInfo.InvariantCulture)));
                index = endLine + 1;
                continue;
            }
            if (line.Trim() == "[TOC]")
            {
                blocks.Add(new ChapterMapBlock("toc", "[TOC]", line, index + 1, index + 1));
                index++;
                continue;
            }
            var paragraphEnd = index;
            while (paragraphEnd + 1 < lines.Length && lines[paragraphEnd + 1].Trim().Length > 0
                && Structural(lines, paragraphEnd + 1) is null)
            {
                paragraphEnd++;
            }
            blocks.Add(new ChapterMapBlock("paragraph", Plain(string.Join(" ", lines[index..(paragraphEnd + 1)])),
                string.Join("\n", lines[index..(paragraphEnd + 1)]), index + 1, paragraphEnd + 1));
            index = paragraphEnd + 1;
        }
        return blocks;
    }

    public static string Plain(string text)
    {
        var withoutImages = System.Text.RegularExpressions.Regex.Replace(text, @"!\[([^\]]*)\]\([^)]*\)", "$1");
        var withoutLinks = System.Text.RegularExpressions.Regex.Replace(withoutImages, @"\[([^\]]+)\]\([^)]*\)", "$1");
        var withoutTags = System.Text.RegularExpressions.Regex.Replace(withoutLinks, "<[^>]*>", string.Empty);
        var withoutMarkers = System.Text.RegularExpressions.Regex.Replace(withoutTags, "[*_~`]", string.Empty);
        var withoutEscapes = System.Text.RegularExpressions.Regex.Replace(withoutMarkers, @"\\([\\*_\[\]`#])", "$1");
        var compact = System.Text.RegularExpressions.Regex.Replace(withoutEscapes, @"\s+", " ");
        return compact.Trim();
    }

    public static string Clip(string text, int limit)
    {
        if (limit <= 0)
        {
            return string.Empty;
        }
        var enumerator = System.Globalization.StringInfo.GetTextElementEnumerator(text);
        var count = 0;
        var builder = new System.Text.StringBuilder();
        while (enumerator.MoveNext())
        {
            if (count >= limit)
            {
                builder.Append('…');
                break;
            }
            builder.Append(enumerator.Current);
            count++;
        }
        return builder.ToString();
    }

    private static (int level, string title)? Heading(string line)
    {
        var match = System.Text.RegularExpressions.Regex.Match(line, @"^ {0,3}(#{1,6})\s+(.+?)(?:\s+#+\s*)?$");
        return match.Success ? (match.Groups[1].Value.Length, match.Groups[2].Value) : null;
    }

    private static int? SetextLevel(string line) => System.Text.RegularExpressions.Regex.IsMatch(line, @"^ {0,3}=+\s*$") ? 1
        : System.Text.RegularExpressions.Regex.IsMatch(line, @"^ {0,3}-+\s*$") ? 2 : null;

    private static bool IsRule(string line) => System.Text.RegularExpressions.Regex.IsMatch(line, @"^\s*(?:---+|\*\*\*+|___+)\s*$");

    private static (int indent, string text, bool? checkedState)? ListItem(string line)
    {
        var match = System.Text.RegularExpressions.Regex.Match(line, @"^(\s*)(?:[-+*]|\d+[.)])\s+(?:\[([ xX])\]\s+)?(.+)$");
        if (match.Success is false)
        {
            return null;
        }
        var indent = match.Groups[1].Value.Replace("\t", "    ").Length;
        bool? checkedState = match.Groups[2].Success ? match.Groups[2].Value.ToLowerInvariant() == "x" : null;
        return (indent, match.Groups[3].Value, checkedState);
    }

    private static (int level, string title)? Structural(string[] lines, int index)
    {
        var line = lines[index];
        if (Heading(line) is { } heading)
        {
            return heading;
        }
        if (ListItem(line) is not null || FenceMarker(line) is not null)
        {
            return (0, line);
        }
        if (line.Trim() == "[TOC]" || line.TrimStart().StartsWith('>') || IsRule(line) || line.Trim() == "$$")
        {
            return (0, line);
        }
        if (index + 1 < lines.Length && SetextLevel(lines[index + 1]) is not null)
        {
            return (0, line);
        }
        return null;
    }

    private static string? FenceMarker(string line)
    {
        var match = System.Text.RegularExpressions.Regex.Match(line, @"^ {0,3}(`{3,}|~{3,})(.*)$");
        return match.Success ? match.Groups[1].Value : null;
    }

    private static bool IsFenceClose(string line, string marker)
    {
        var trimmed = line.Trim();
        return trimmed.Length >= marker.Length
            && trimmed.All(character => character == marker[0]);
    }
}
