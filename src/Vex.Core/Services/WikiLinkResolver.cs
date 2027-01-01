using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;

namespace Vex.Core.Services;

public sealed record WikiLinkSyntax(string Target, string Label, int Start, int Length);

public static class WikiLinkResolver
{
    private static readonly Regex WikiPattern =
        new(@"\[\[([^\[\]|]+)(?:\|([^\[\]]+))?\]\]", RegexOptions.Compiled);

    private static readonly string[] DocumentExtensions = [".md", ".markdown", ".mdown"];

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
        var usesCrLf = markdown.Contains("\r\n", StringComparison.Ordinal);
        var lines = markdown.Replace("\r\n", "\n").Split('\n');
        var result = new List<string>(lines.Length);
        var inFence = false;
        var fenceMarker = string.Empty;
        foreach (var line in lines)
        {
            if (inFence)
            {
                result.Add(line);
                if (IsClosingFence(line, fenceMarker)) inFence = false;
                continue;
            }
            var marker = OpeningFence(line);
            if (marker is not null)
            {
                inFence = true;
                fenceMarker = marker;
                result.Add(line);
                continue;
            }
            result.Add(PatchLine(line, urlFactory));
        }
        return string.Join(usesCrLf ? "\r\n" : "\n", result);
    }

    private static string? OpeningFence(string line)
    {
        var trimmed = line.TrimStart();
        if (trimmed.StartsWith("```", StringComparison.Ordinal)) return "```";
        if (trimmed.StartsWith("~~~", StringComparison.Ordinal)) return "~~~";
        return null;
    }

    private static bool IsClosingFence(string line, string fenceMarker)
    {
        var trimmed = line.Trim();
        return trimmed.Length == fenceMarker.Length && trimmed.StartsWith(fenceMarker, StringComparison.Ordinal);
    }

    private static string PatchLine(string line, Func<string, string> urlFactory)
    {
        if (!line.Contains("[[", StringComparison.Ordinal)) return line;
        if (line.Count(character => character == '`') % 2 == 1) return line;
        var segments = SplitInlineCode(line);
        var result = new StringBuilder(line.Length);
        foreach (var (text, isCode) in segments)
        {
            result.Append(isCode ? text : PatchSegment(text, urlFactory));
        }
        return result.ToString();
    }

    private static string PatchSegment(string text, Func<string, string> urlFactory)
    {
        return WikiPattern.Replace(text, match =>
        {
            var backslashes = 0;
            for (var index = match.Index - 1; index >= 0 && text[index] == '\\'; index--) backslashes++;
            if (backslashes % 2 == 1) return match.Value;
            var target = match.Groups[1].Value.Trim();
            if (target.Length == 0) return match.Value;
            var label = match.Groups[2].Success ? match.Groups[2].Value.Trim() : target;
            var escaped = label.Replace("[", "\\[").Replace("]", "\\]");
            return "[" + escaped + "](" + urlFactory(target) + ")";
        });
    }

    private static List<(string Text, bool IsCode)> SplitInlineCode(string line)
    {
        var segments = new List<(string, bool)>();
        var buffer = new StringBuilder();
        var inCode = false;
        var index = 0;
        while (index < line.Length)
        {
            if (line[index] == '`')
            {
                var runStart = index;
                while (index < line.Length && line[index] == '`') index++;
                if (buffer.Length > 0)
                {
                    segments.Add((buffer.ToString(), inCode));
                    buffer.Clear();
                }
                segments.Add((line[runStart..index], true));
                inCode = !inCode;
            }
            else
            {
                buffer.Append(line[index]);
                index++;
            }
        }
        if (buffer.Length > 0) segments.Add((buffer.ToString(), inCode));
        return segments;
    }

    public static string? Resolve(string target, string? currentDocumentPath, IReadOnlyList<string> roots)
    {
        var normalized = target.Trim().Replace('\\', '/');
        if (normalized.Length == 0) return null;
        var fragmentIndex = normalized.IndexOf('#');
        if (fragmentIndex >= 0) normalized = normalized[..fragmentIndex].Trim();
        if (normalized.Length == 0) return null;
        if (Path.IsPathRooted(normalized)) return null;
        var candidates = ExpansionCandidates(normalized).ToArray();
        if (currentDocumentPath is { } current && Path.GetDirectoryName(Path.GetFullPath(current)) is { } directory)
        {
            foreach (var candidate in candidates)
            {
                var path = Path.GetFullPath(Path.Combine(directory, candidate));
                if (IsWithin(path, directory) && File.Exists(path)) return path;
            }
        }
        var names = candidates.Select(Path.GetFileName).ToHashSet(OperatingSystem.IsWindows() ? StringComparer.OrdinalIgnoreCase : StringComparer.Ordinal);
        foreach (var root in roots)
        {
            if (!Directory.Exists(root)) continue;
            var fullRoot = Path.GetFullPath(root);
            try
            {
                foreach (var candidate in candidates)
                {
                    var rooted = Path.GetFullPath(Path.Combine(fullRoot, candidate));
                    if (IsWithin(rooted, fullRoot) && File.Exists(rooted)) return rooted;
                }
                var hits = Directory.EnumerateFiles(fullRoot, "*.*", SearchOption.AllDirectories)
                    .Where(file => IsDocumentExtension(Path.GetExtension(file)))
                    .Where(file => names.Contains(Path.GetFileName(file)))
                    .ToList();
                if (hits.Count == 1) return Path.GetFullPath(hits[0]);
                if (hits.Count > 1) return null;
            }
            catch (Exception error) when (error is IOException or UnauthorizedAccessException)
            {
                CodeWF.Toolkit.Logging.Logger.Warn($"[WikiLink] {error.Message}", error);
            }
        }
        return null;
    }

    private static bool IsWithin(string fullPath, string boundary)
    {
        var normalizedBoundary = boundary.TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);
        var comparison = OperatingSystem.IsWindows() ? StringComparison.OrdinalIgnoreCase : StringComparison.Ordinal;
        if (string.Equals(fullPath, normalizedBoundary, comparison)) return true;
        return fullPath.StartsWith(normalizedBoundary + Path.DirectorySeparatorChar, comparison);
    }

    private static bool IsDocumentExtension(string extension) =>
        ((IEnumerable<string>)DocumentExtensions).Contains(extension, StringComparer.OrdinalIgnoreCase);

    private static IEnumerable<string> ExpansionCandidates(string normalized)
    {
        yield return normalized;
        if (IsDocumentExtension(Path.GetExtension(normalized)))
        {
            yield break;
        }
        foreach (var extension in DocumentExtensions)
        {
            yield return normalized + extension;
        }
    }
}
