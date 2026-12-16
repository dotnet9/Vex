using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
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
            .Where(path => !IsSkipped(path) && DocumentStore.IsMarkdownFile(path))
            .OrderBy(path => path, StringComparer.OrdinalIgnoreCase);
        foreach (var file in files)
        {
            try
            {
                var content = await File.ReadAllTextAsync(file);
                var hits = CollectHits(content, query, caseSensitive, maxHitsPerFile);
                if (hits.Count > 0)
                {
                    results.Add(new FileSearchResult(file, Path.GetFileName(file), hits));
                }
            }
            catch (IOException)
            {
            }
        }
        return results;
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
