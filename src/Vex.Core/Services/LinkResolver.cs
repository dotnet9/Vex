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
    public static bool DomainMismatch(string? text, string url)
    {
        if (string.IsNullOrWhiteSpace(text) || !Uri.TryCreate(url, UriKind.Absolute, out var target)
            || target.Scheme is not ("http" or "https")) return false;
        var label = text.Trim();
        if (!label.Contains("://", StringComparison.Ordinal)) label = "https://" + label;
        return Uri.TryCreate(label, UriKind.Absolute, out var shown) && shown.Scheme is "http" or "https"
            && (shown.Host.Contains('.') || shown.IsLoopback)
            && !string.Equals(shown.IdnHost.TrimEnd('.'), target.IdnHost.TrimEnd('.'), StringComparison.OrdinalIgnoreCase);
    }

    public static (string Label, string Url)? AtOffset(string source, int offset)
    {
        var hit = SpanAtOffset(source, offset);
        return hit is null ? null : (hit.Value.Label, hit.Value.Url);
    }

    public static (string Label, string Url, int Start, int End)? SpanAtOffset(string source, int offset)
    {
        if (source.Length == 0 || offset < 0 || offset > source.Length) return null;
        var start = offset == 0 ? 0 : source.LastIndexOf('\n', offset - 1) + 1;
        var end = source.IndexOf('\n', offset);
        if (end < 0) end = source.Length;
        while (start < end)
        {
            var left = source.IndexOf('[', start, end - start);
            if (left < 0 || left > offset) break;
            var middle = source.IndexOf("](", left + 1, end - left - 1, StringComparison.Ordinal);
            if (middle < 0) break;
            var nested = source.LastIndexOf('[', middle, middle - left + 1);
            var depth = 1;
            var right = middle + 2;
            for (; right < end; right++)
            {
                if (source[right] == '\\') { right++; continue; }
                if (source[right] == '(') depth++;
                if (source[right] == ')' && --depth == 0) break;
            }
            if (right >= end) break;
            if (nested <= offset && offset <= right + 1 && (nested == 0 || source[nested - 1] is not ('!' or '\\')))
            {
                var url = source[(middle + 2)..right].Trim();
                var title = url.IndexOf(" \"", StringComparison.Ordinal);
                if (title > 0) url = url[..title];
                return (source[(nested + 1)..middle], url.Trim('<', '>'), nested, right + 1);
            }
            start = right + 1;
        }
        return null;
    }

    public static ResolvedLink Resolve(string? url, string? documentPath)
    {
        if (string.IsNullOrWhiteSpace(url)) return new(ResolvedLinkKind.NotFound, string.Empty);
        var trimmed = url.Trim();
        if (trimmed.StartsWith('#')) return new(ResolvedLinkKind.NotFound, string.Empty);
        string full;
        try
        {
            if (Uri.TryCreate(trimmed, UriKind.Absolute, out var uri) && !Path.IsPathFullyQualified(trimmed))
            {
                if (uri.Scheme is "http" or "https" or "mailto") return new(ResolvedLinkKind.Web, uri.AbsoluteUri);
                if (!uri.IsFile) return new(ResolvedLinkKind.NotFound, string.Empty);
                trimmed = uri.LocalPath;
            }
            else
            {
                var anchor = trimmed.IndexOfAny(['#', '?']);
                if (anchor >= 0) trimmed = trimmed[..anchor];
                trimmed = Uri.UnescapeDataString(trimmed);
            }
            if (!Path.IsPathFullyQualified(trimmed) && string.IsNullOrEmpty(documentPath)) return new(ResolvedLinkKind.NotFound, string.Empty);
            full = Path.IsPathFullyQualified(trimmed)
                ? Path.GetFullPath(trimmed)
                : Path.GetFullPath(trimmed, Path.GetDirectoryName(Path.GetFullPath(documentPath!))!);
        }
        catch (Exception error) when (error is IOException or ArgumentException or NotSupportedException or UriFormatException)
        {
            CodeWF.Toolkit.Logging.Logger.Warn($"[Link.Resolve] {error.Message}", error);
            return new(ResolvedLinkKind.NotFound, string.Empty);
        }
        if (Directory.Exists(full)) return new(ResolvedLinkKind.Directory, full);
        if (File.Exists(full))
        {
            return Path.GetExtension(full).ToLowerInvariant() is ".md" or ".markdown" or ".mdown" or ".txt"
                ? new(ResolvedLinkKind.OpenInApp, full)
                : new(ResolvedLinkKind.File, full);
        }
        var withMarkdown = full.EndsWith(".md", StringComparison.OrdinalIgnoreCase) ? full : full + ".md";
        if (File.Exists(withMarkdown)) return new(ResolvedLinkKind.OpenInApp, withMarkdown);
        return new(ResolvedLinkKind.NotFound, full);
    }
}
