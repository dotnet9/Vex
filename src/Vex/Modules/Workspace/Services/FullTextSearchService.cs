using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;

namespace Vex.Modules.Workspace.Services;

public sealed record SearchHit(string FilePath, string FileName, int Line, int Column, string LineText, int Length)
{
    public string Prefix => LineText[..(Column - 1)].TrimStart() is { Length: > 12 } text
        ? "…" + text[^12..] : LineText[..(Column - 1)].TrimStart();
    public string Match => LineText.Substring(Column - 1, Length);
    public string Suffix => LineText[(Column - 1 + Length)..].TrimEnd();
}

public sealed record FileSearchResult(string FilePath, string FileName, IReadOnlyList<SearchHit> Hits, int MatchCount);

public sealed record WorkspaceSearchRow(FileSearchResult File, SearchHit? Hit);

public static class FullTextSearchService
{
    public static async Task<IReadOnlyList<FileSearchResult>> SearchAsync(
        string rootPath, string query, bool caseSensitive, int maxHitsPerFile = 3)
    {
        var results = new List<FileSearchResult>();
        if (string.IsNullOrWhiteSpace(query) || !Directory.Exists(rootPath))
        {
            return results;
        }
        var files = Directory.EnumerateFiles(rootPath, "*", SearchOption.AllDirectories)
            .Where(path => !IsSkipped(Path.GetRelativePath(rootPath, path)) && DocumentStore.IsMarkdownFile(path))
            .OrderBy(path => path, StringComparer.OrdinalIgnoreCase);
        return await SearchFilesAsync(files, query, caseSensitive, maxHitsPerFile, true, false, CancellationToken.None);
    }

    public static async Task<FileSearchResult[]> SearchFilesAsync(IEnumerable<string> files, string query,
        bool caseSensitive, int maxHitsPerFile, bool includeBody, bool includeName, CancellationToken token,
        string? activePath = null, string? activeText = null)
    {
        if (string.IsNullOrWhiteSpace(query)) return [];
        var comparison = caseSensitive ? StringComparison.Ordinal : StringComparison.OrdinalIgnoreCase;
        var results = new List<FileSearchResult>();
        foreach (var file in files)
        {
            token.ThrowIfCancellationRequested();
            var name = Path.GetFileName(file);
            var hits = new List<SearchHit>();
            var count = 0;
            if (includeBody)
            {
                try
                {
                    var content = activeText is not null && string.Equals(file, activePath,
                        OperatingSystem.IsWindows() ? StringComparison.OrdinalIgnoreCase : StringComparison.Ordinal)
                        ? activeText : await File.ReadAllTextAsync(file, token);
                    count = CollectHits(file, name, content, query, comparison, maxHitsPerFile, hits, token);
                }
                catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
                {
                    CodeWF.Toolkit.Logging.Logger.Warn($"[FullTextSearch] {exception.Message}", exception);
                }
            }
            if (count > 0 || (includeName && name.Contains(query, comparison)))
            {
                results.Add(new FileSearchResult(file, name, hits, count));
            }
        }
        return results.ToArray();
    }

    public static IEnumerable<string> Paths(IReadOnlyList<FileNode> tree)
    {
        foreach (var node in tree)
        {
            if (!node.IsDirectory)
            {
                yield return node.FullPath;
                continue;
            }
            foreach (var path in Paths(node.Children)) yield return path;
        }
    }

    private static int CollectHits(string file, string name, string content, string query, StringComparison comparison,
        int limit, List<SearchHit> hits, CancellationToken token)
    {
        var count = 0;
        var line = 0;
        foreach (var lineText in content.AsSpan().EnumerateLines())
        {
            token.ThrowIfCancellationRequested();
            line++;
            var column = lineText.IndexOf(query, comparison);
            if (column < 0) continue;
            count++;
            if (hits.Count < limit)
                hits.Add(new SearchHit(file, name, line, column + 1, lineText.ToString(), query.Length));
        }
        return count;
    }

    private static bool IsSkipped(string path)
    {
        foreach (var segment in path.Split(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar))
        {
            var name = segment.ToLowerInvariant();
            if (name is ".git" or "bin" or "obj" or "node_modules" or "temp_files")
            {
                return true;
            }
        }
        return false;
    }
}
