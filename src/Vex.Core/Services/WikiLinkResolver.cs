using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;

namespace Vex.Core.Services;

public sealed record WikiLinkSyntax(string Target, string Label, int Start, int Length);

public static class WikiLinkResolver
{
    private static readonly Regex WikiPattern =
        new(@"\[\[([^\[\]|]+)(?:\|([^\[\]]+))?\]\]", RegexOptions.Compiled);

    public static IEnumerable<WikiLinkSyntax> Parse(string markdown)
    {
        foreach (Match match in WikiPattern.Matches(markdown))
        {
            var target = match.Groups[1].Value.Trim();
            if (target.Length == 0) continue;
            var label = match.Groups[2].Success ? match.Groups[2].Value.Trim() : target;
            yield return new WikiLinkSyntax(target, label, match.Index, match.Length);
        }
    }

    public static string Patch(string markdown, Func<string, string> urlFactory)
    {
        return WikiPattern.Replace(markdown, match =>
        {
            var target = match.Groups[1].Value.Trim();
            if (target.Length == 0) return match.Value;
            var label = match.Groups[2].Success ? match.Groups[2].Value.Trim() : target;
            var escaped = label.Replace("[", "\\[").Replace("]", "\\]");
            return "[" + escaped + "](" + urlFactory(target) + ")";
        });
    }

    public static string? Resolve(string target, string? currentDocumentPath, IReadOnlyList<string> roots)
    {
        var normalized = target.Trim().Replace('\\', '/');
        if (normalized.Length == 0) return null;
        var candidates = ExpansionCandidates(normalized).ToArray();
        if (currentDocumentPath is { } current && Path.GetDirectoryName(Path.GetFullPath(current)) is { } directory)
        {
            foreach (var candidate in candidates)
            {
                var path = Path.GetFullPath(Path.Combine(directory, candidate));
                if (File.Exists(path)) return path;
            }
        }
        var comparison = OperatingSystem.IsWindows() ? StringComparison.OrdinalIgnoreCase : StringComparison.Ordinal;
        foreach (var root in roots)
        {
            if (!Directory.Exists(root)) continue;
            try
            {
                foreach (var candidate in candidates)
                {
                    var candidateName = Path.GetFileName(candidate);
                    var hit = Directory.EnumerateFiles(root, "*.md", SearchOption.AllDirectories)
                        .FirstOrDefault(file => Path.GetFileName(file).Equals(candidateName, comparison));
                    if (hit is not null) return Path.GetFullPath(hit);
                }
            }
            catch (Exception error) when (error is IOException or UnauthorizedAccessException)
            {
                CodeWF.Toolkit.Logging.Logger.Warn($"[WikiLink] {error.Message}", error);
            }
        }
        return null;
    }

    private static IEnumerable<string> ExpansionCandidates(string normalized)
    {
        yield return normalized;
        if (!string.Equals(Path.GetExtension(normalized), ".md", StringComparison.OrdinalIgnoreCase))
        {
            yield return normalized + ".md";
        }
    }
}
