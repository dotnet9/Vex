using System;
using System.Collections.Generic;
using System.IO;
using System.Text.RegularExpressions;

namespace Vex.Core.Services;

public sealed record UpdateChangelogEntry(string Group, string Text);

public sealed record UpdateChangelogSection(string Date, IReadOnlyList<UpdateChangelogEntry> Entries);

public static class UpdateChangelog
{
    private static readonly Regex SectionRegex = new("^## V[^（]*（(?<date>[^）]*)）", RegexOptions.Multiline | RegexOptions.Compiled);
    private static readonly Regex ItemRegex = new("^- \\[[^]]+\\]-\\s*(?<text>.+)$", RegexOptions.Multiline | RegexOptions.Compiled);
    private static readonly Regex TagRegex = new("^- \\[(?<tag>[^]]+)\\]", RegexOptions.Multiline | RegexOptions.Compiled);

    public static string GroupKey(string tag) => tag switch
    {
        "新增" => "new",
        "优化" => "opt",
        "修复" => "fix",
        "移除" => "rm",
        _ => "opt",
    };

    public static UpdateChangelogSection? Parse(string? markdown, string version)
    {
        if (string.IsNullOrWhiteSpace(markdown) || string.IsNullOrWhiteSpace(version)) return null;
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
                entries.Add(new UpdateChangelogEntry(GroupKey(tag), item.Groups["text"].Value.Trim()));
            }
            return new UpdateChangelogSection(match.Groups["date"].Value, entries);
        }
        return null;
    }

    public static string? LoadInstalled()
    {
        var path = Path.Combine(AppContext.BaseDirectory, "docs", "更新日志.md");
        return File.Exists(path) ? File.ReadAllText(path) : null;
    }
}
