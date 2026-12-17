using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;

namespace Vex.Modules.Workspace.Services;

public sealed record SearchHit(string FilePath, string FileName, int Line, int Column, string LineText);

public sealed record FileSearchResult(string FilePath, string FileName, IReadOnlyList<SearchHit> Hits);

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
        bool caseSensitive, int maxHitsPerFile, bool includeBody, bool includeName, CancellationToken token)
    {
        var comparison = caseSensitive ? StringComparison.Ordinal : StringComparison.OrdinalIgnoreCase;
        var results = new List<FileSearchResult>();
        foreach (var file in files)
        {
            token.ThrowIfCancellationRequested();
            var name = Path.GetFileName(file);
            var hits = new List<SearchHit>();
            if (includeBody)
            {
                try
                {
                    var content = await File.ReadAllTextAsync(file, token);
                    hits = CollectHits(content, query, caseSensitive, maxHitsPerFile);
                }
                catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
                {
                    CodeWF.Toolkit.Logging.Logger.Warn($"[FullTextSearch] {exception.Message}", exception);
                }
            }
            if (hits.Count > 0 || (includeName && name.Contains(query, comparison)))
            {
                results.Add(new FileSearchResult(file, name, hits));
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

    private static List<SearchHit> CollectHits(string content, string query, bool caseSensitive, int maxHits)
    {
        var hits = new List<SearchHit>();
        var comparison = caseSensitive ? StringComparison.Ordinal : StringComparison.OrdinalIgnoreCase;
        var offset = 0;
        var line = 0;
        while (hits.Count < maxHits)
        {
            var newlineIndex = content.IndexOf('\n', offset);
            var lineLength = newlineIndex < 0 ? content.Length - offset : newlineIndex - offset;
            var lineText = content.Substring(offset, lineLength).TrimEnd('\r');
            line++;
            var column = lineText.IndexOf(query, comparison);
            if (column >= 0)
            {
                hits.Add(new SearchHit(string.Empty, string.Empty, line, column + 1, lineText.Trim()));
            }
            if (newlineIndex < 0)
            {
                break;
            }
            offset = newlineIndex + 1;
        }
        return hits;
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
