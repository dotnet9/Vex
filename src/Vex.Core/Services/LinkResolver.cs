using System;
using System.IO;

namespace Vex.Core.Services;

public enum ResolvedLinkKind
{
    Web,
    OpenInApp,
    Directory,
    File,
    NotFound,
}

public sealed record ResolvedLink(ResolvedLinkKind Kind, string Path);

public static class LinkResolver
{
    public static ResolvedLink Resolve(string? url, string? documentPath)
    {
        if (string.IsNullOrWhiteSpace(url)) return new(ResolvedLinkKind.NotFound, string.Empty);
        var trimmed = url.Trim();
        if (trimmed.StartsWith('#')) return new(ResolvedLinkKind.NotFound, string.Empty);
        if (trimmed.StartsWith("http://", StringComparison.OrdinalIgnoreCase)
            || trimmed.StartsWith("https://", StringComparison.OrdinalIgnoreCase)
            || trimmed.StartsWith("mailto:", StringComparison.OrdinalIgnoreCase))
        {
            return new(ResolvedLinkKind.Web, trimmed);
        }
        var docDir = string.IsNullOrWhiteSpace(documentPath)
            ? string.Empty
            : Path.GetDirectoryName(Path.GetFullPath(documentPath)) ?? string.Empty;
        var combined = Path.IsPathRooted(trimmed)
            ? trimmed
            : Path.Combine(docDir, trimmed.Replace('/', Path.DirectorySeparatorChar));
        string full;
        try
        {
            full = Path.GetFullPath(combined);
        }
        catch (Exception)
        {
            return new(ResolvedLinkKind.NotFound, string.Empty);
        }
        if (Directory.Exists(full)) return new(ResolvedLinkKind.Directory, full);
        if (File.Exists(full))
        {
            return Path.GetExtension(full).Equals(".md", StringComparison.OrdinalIgnoreCase)
                ? new(ResolvedLinkKind.OpenInApp, full)
                : new(ResolvedLinkKind.File, full);
        }
        var withMarkdown = full.EndsWith(".md", StringComparison.OrdinalIgnoreCase) ? full : full + ".md";
        if (File.Exists(withMarkdown)) return new(ResolvedLinkKind.OpenInApp, withMarkdown);
        return new(ResolvedLinkKind.NotFound, full);
    }
}
