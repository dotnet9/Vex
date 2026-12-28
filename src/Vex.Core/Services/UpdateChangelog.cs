using System;
using System.Collections.Generic;
using System.IO;
using System.Text.RegularExpressions;

namespace Vex.Core.Services;

public sealed record UpdateChangelogEntry(string Group, string Text);

public sealed record UpdateChangelogSection(string Date, IReadOnlyList<UpdateChangelogEntry> Entries);

public static class UpdateChangelog
{
    public const string KindNew = "new";
    public const string KindOpt = "opt";
    public const string KindFix = "fix";
    public const string KindRemove = "remove";


    private static readonly Regex SectionRegex = new("^## V[^（]*（(?<date>[^）]*)）", RegexOptions.Multiline | RegexOptions.Compiled);
    private static readonly Regex ItemRegex = new("^- \\[[^]]+\\]-\\s*(?<text>.+)$", RegexOptions.Multiline | RegexOptions.Compiled);
    private static readonly Regex TagRegex = new("^- \\[(?<tag>[^]]+)\\]", RegexOptions.Multiline | RegexOptions.Compiled);

    public static UpdateChangelogSection? Parse(string? markdown, string version, IReadOnlyDictionary<string, string> markers)
    {
        if (string.IsNullOrWhiteSpace(markdown) || string.IsNullOrWhiteSpace(version)) return null;
        markdown = markdown.Replace("\r\n", "\n");
        var normalized = version.TrimStart('v', 'V').Trim();
        foreach (var match in SectionRegex.Matches(markdown).Cast<Match>())
        {
            var heading = match.Value.TrimStart('#', ' ').TrimStart('V').Trim();
            if (!heading.StartsWith(normalized, StringComparison.OrdinalIgnoreCase)) continue;
            var bodyStart = match.Index + match.Length;
            var next = SectionRegex.Match(markdown, bodyStart);
            var body = next.Success ? markdown[bodyStart..next.Index] : markdown[bodyStart..];
            var entries = new List<UpdateChangelogEntry>();
            foreach (Match item in ItemRegex.Matches(body))
            {
                var lineStart = item.Index;
                var lineEnd = body.IndexOf('\n', lineStart) < 0 ? body.Length : body.IndexOf('\n', lineStart);
                var tagMatch = TagRegex.Match(body[lineStart..lineEnd]);
                var tag = tagMatch.Success ? tagMatch.Groups["tag"].Value : string.Empty;
                entries.Add(new UpdateChangelogEntry(KindOf(markers, tag), item.Groups["text"].Value.Trim()));
            }
            return new UpdateChangelogSection(match.Groups["date"].Value, entries);
        }
        return null;
    }

    public static string KindOf(IReadOnlyDictionary<string, string> markers, string tag)
    {
        return markers.TryGetValue(tag, out var kind) ? kind : KindOpt;
    }

    public static string? LoadInstalled(string? culture)
    {
        var candidates = string.IsNullOrWhiteSpace(culture)
            ? [Path.Combine("docs", "更新日志.md")]
            : new[] { Path.Combine("docs", $"更新日志-{culture}.md"), Path.Combine("docs", "更新日志.md") };
        foreach (var path in candidates)
        {
            var full = Path.Combine(AppContext.BaseDirectory, path);
            if (File.Exists(full)) return File.ReadAllText(full);
        }
        return null;
    }
}
