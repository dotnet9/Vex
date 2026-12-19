using System.Diagnostics.CodeAnalysis;

namespace CodeWF.Avalonia.Markdown.Helpers;

public static class MarkdownLinkPathResolver
{
    public static bool TryResolveLocalPath(string? url, string? basePath, [NotNullWhen(true)] out string? resolvedPath)
    {
        resolvedPath = null;
        var source = url?.Trim();
        if (string.IsNullOrWhiteSpace(source) || source.StartsWith('#')) return false;

        if (Uri.TryCreate(source, UriKind.Absolute, out var uri))
        {
            if (!uri.IsFile) return false;
            resolvedPath = Path.GetFullPath(uri.LocalPath);
            return true;
        }

        var raw = source.Replace('/', Path.DirectorySeparatorChar);
        var decoded = Decode(raw);
        if (Path.IsPathRooted(raw))
        {
            resolvedPath = TrimEndingDirectorySeparator(Path.GetFullPath(PreferExisting(raw, decoded)));
            return true;
        }

        var baseDirectory = ResolveBaseDirectory(basePath) ?? AppContext.BaseDirectory;
        foreach (var candidate in Candidates(raw, decoded))
        {
            var combined = Path.GetFullPath(Path.Combine(baseDirectory, candidate));
            if (File.Exists(combined) || Directory.Exists(combined))
            {
                resolvedPath = TrimEndingDirectorySeparator(combined);
                return true;
            }
        }

        resolvedPath = TrimEndingDirectorySeparator(Path.GetFullPath(Path.Combine(baseDirectory, decoded ?? raw)));
        return true;
    }

    private static string TrimEndingDirectorySeparator(string path)
    {
        var trimmed = Path.TrimEndingDirectorySeparator(path);
        var root = Path.GetPathRoot(path);
        return root is not null && trimmed.Length < root.Length ? path : trimmed;
    }

    public static bool Exists(string path) => File.Exists(path) || Directory.Exists(path);

    private static IEnumerable<string> Candidates(string raw, string? decoded)
    {
        yield return raw;
        if (!string.IsNullOrEmpty(decoded) && !string.Equals(decoded, raw, StringComparison.Ordinal))
        {
            yield return decoded;
        }
    }

    private static string PreferExisting(string raw, string? decoded)
    {
        if (!string.IsNullOrEmpty(decoded) && !string.Equals(decoded, raw, StringComparison.Ordinal)
            && (File.Exists(decoded) || Directory.Exists(decoded)))
        {
            return decoded;
        }

        return raw;
    }

    private static string? Decode(string source)
    {
        try
        {
            return Uri.UnescapeDataString(source);
        }
        catch (UriFormatException)
        {
            return null;
        }
    }

    private static string? ResolveBaseDirectory(string? basePath)
    {
        var trimmed = basePath?.Trim();
        if (string.IsNullOrWhiteSpace(trimmed)) return null;
        try
        {
            var fullPath = Path.GetFullPath(trimmed);
            if (Directory.Exists(fullPath)) return fullPath;
            return Path.GetDirectoryName(fullPath);
        }
        catch (Exception ex) when (ex is ArgumentException or NotSupportedException or PathTooLongException)
        {
            return null;
        }
    }
}
