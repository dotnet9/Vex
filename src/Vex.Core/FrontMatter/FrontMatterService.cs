using System;
using System.Collections.Generic;

namespace Vex.Core.FrontMatter;

public sealed record FrontMatterEntry(string Key, string Value);

public sealed record FrontMatterResult(bool HasFrontMatter, string RawFrontMatter, IReadOnlyList<FrontMatterEntry> Entries, string Body);

public static class FrontMatterService
{
    public static FrontMatterResult Parse(string markdown)
    {
        if (string.IsNullOrEmpty(markdown))
        {
            return new FrontMatterResult(false, string.Empty, [], markdown ?? string.Empty);
        }
        var normalized = markdown.Replace("\r\n", "\n");
        var lines = normalized.Split('\n');
        if (lines.Length < 2 || lines[0].TrimEnd() != "---")
        {
            return new FrontMatterResult(false, string.Empty, [], markdown);
        }
        var closingIndex = -1;
        for (var i = 1; i < lines.Length; i++)
        {
            if (lines[i].TrimEnd() == "---" || lines[i].TrimEnd() == "...")
            {
                closingIndex = i;
                break;
            }
        }
        if (closingIndex < 0)
        {
            return new FrontMatterResult(false, string.Empty, [], markdown);
        }
        var entries = new List<FrontMatterEntry>();
        for (var i = 1; i < closingIndex; i++)
        {
            var line = lines[i];
            if (line.Trim().Length == 0)
            {
                continue;
            }
            var separator = line.IndexOf(':');
            if (separator <= 0)
            {
                continue;
            }
            var key = line[..separator].Trim();
            var value = line[(separator + 1)..].Trim();
            entries.Add(new FrontMatterEntry(key, value));
        }
        var bodyStart = normalized.IndexOf('\n', normalized.IndexOf("---", StringComparison.Ordinal)) ;
        var bodyOffset = 0;
        for (var i = 0; i <= closingIndex; i++)
        {
            bodyOffset += lines[i].Length + 1;
        }
        var body = normalized.Length >= bodyOffset ? normalized[bodyOffset..] : string.Empty;
        var rawEnd = bodyOffset > 0 ? Math.Min(bodyOffset, normalized.Length) : 0;
        var raw = normalized[..rawEnd].TrimEnd('\n');
        return new FrontMatterResult(true, raw, entries, body);
    }
}
